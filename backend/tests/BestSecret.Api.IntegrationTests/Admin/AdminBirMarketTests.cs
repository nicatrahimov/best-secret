using System.Net;
using System.Net.Http.Json;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Api.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BestSecret.Api.IntegrationTests.Admin;

public sealed class AdminBirMarketTests(BestSecretApiFactory factory) : IClassFixture<BestSecretApiFactory>
{
    [Fact]
    public async Task Failed_imports_keep_the_product_link_and_are_visible_only_to_admins()
    {
        var ct = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("api/v1/admin/birmarket/failures", ct)).StatusCode);
        using var admin = await factory.CreateAdminClientAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var failures = scope.ServiceProvider.GetRequiredService<IBirMarketImportFailures>();
        const string source = "900001";
        const string url = "https://birmarket.az/product/900001-fixture";
        var failure = new BirMarketImportFailure(source, url, "Fixture", "TREND", "image", "Missing", 404)
        { ImageUrls = ["https://cdn.example.com/missing.webp"] };
        await failures.SaveAsync([failure], []);
        await failures.SaveAsync([failure], []);
        var rows = await admin.GetFromJsonAsync<BirMarketFailedImport[]>("api/v1/admin/birmarket/failures", ct);
        var item = Assert.Single(rows!, item => item.SourceId == source);
        Assert.Equal(url, item.ProductUrl);
        Assert.Equal(404, item.HttpStatus);
        Assert.Equal(2, item.Attempts);
        Assert.NotNull(item.ImageUrls);
        Assert.Equal(["https://cdn.example.com/missing.webp"], item.ImageUrls);
        await failures.SaveAsync([], [source]);
        rows = await admin.GetFromJsonAsync<BirMarketFailedImport[]>("api/v1/admin/birmarket/failures", ct);
        Assert.DoesNotContain(rows!, item => item.SourceId == source);
    }
    [Fact]
    public async Task Admin_can_read_persisted_recent_warnings_but_anonymous_users_cannot()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("api/v1/admin/birmarket/warnings", cancellationToken)).StatusCode);
        using var admin = await factory.CreateAdminClientAsync();
        var jobId = Guid.CreateVersion7();
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISaveBirMarketSyncWarningsCommand>()
            .ExecuteAsync(jobId, "warning", ["Product could not be added", "Image download failed"]);

        var warnings = await admin.GetFromJsonAsync<BirMarketSyncWarning[]>("api/v1/admin/birmarket/warnings", cancellationToken);
        Assert.NotNull(warnings);
        var matching = warnings.Where(warning => warning.JobId == jobId).ToList();
        Assert.Equal(2, matching.Count);
        Assert.All(matching, warning => Assert.Equal("warning", warning.Severity));
        Assert.Contains(matching, warning => warning.Message == "Product could not be added");
        Assert.Contains(matching, warning => warning.Message == "Image download failed");
    }

    [Fact]
    public async Task Admin_manages_stores_and_stock_reconciliation_preserves_other_store_sources()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        var unauthorized = await anonymous.GetAsync("api/v1/admin/birmarket/stores", cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        using var admin = await factory.CreateAdminClientAsync();
        var stores = await admin.GetFromJsonAsync<BirMarketStore[]>("api/v1/admin/birmarket/stores", cancellationToken);
        Assert.NotNull(stores);
        Assert.Equal(2, stores.Length);
        var createdResponse = await admin.PostAsJsonAsync("api/v1/admin/birmarket/stores",
            new SaveBirMarketStoreRequest("New shop", "https://birmarket.az/merchant/99999-new-shop"), cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var added = await createdResponse.Content.ReadFromJsonAsync<BirMarketStore>(cancellationToken);
        Assert.NotNull(added);
        var toggled = await admin.PatchAsJsonAsync($"api/v1/admin/birmarket/stores/{added.Id}", new SetBirMarketStoreEnabledRequest(false), cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, toggled.StatusCode);

        var productId = Guid.CreateVersion7();
        var variantId = Guid.CreateVersion7();
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using (var insert = new NpgsqlCommand("""
            INSERT INTO products(id, brand, name_az, name_en, slug_az, slug_en, external_ref)
            VALUES (@productId, 'Brand', 'Test', 'Test', 'test-az', 'test-en', 'birmarket:111');
            INSERT INTO product_variants(id, product_id, price, in_stock, is_default)
            VALUES (@variantId, @productId, 10, false, true);
            """, connection))
        {
            insert.Parameters.AddWithValue("productId", productId);
            insert.Parameters.AddWithValue("variantId", variantId);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var links = scope.ServiceProvider.GetRequiredService<IBirMarketSourceLinks>();
        var first = stores[0];
        var second = stores[1];
        var priority = await admin.PatchAsJsonAsync($"api/v1/admin/birmarket/stores/{second.Id}/priority", new SetBirMarketStorePriorityRequest(1), cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, priority.StatusCode);
        priority = await admin.PatchAsJsonAsync($"api/v1/admin/birmarket/stores/{first.Id}/priority", new SetBirMarketStorePriorityRequest(9), cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, priority.StatusCode);
        var mapped = new Dictionary<string, Guid> { ["111"] = variantId };
        MerchantListing Listing(BirMarketStore store) => new("111", new Uri("https://birmarket.az/product/111-test"), store.Id == second.Id ? 20 : 10,
            store.Id == second.Id ? 15 : null, store.Name, store.Id);
        var initial = await links.ExecuteAsync([new(first.Id, ["111"]), new(second.Id, ["111"])], [Listing(first), Listing(second)], mapped, true, cancellationToken);
        Assert.Equal(1, initial.Available);
        await using (var price = new NpgsqlCommand("SELECT price, sale_price FROM product_variants WHERE id = @variantId", connection))
        {
            price.Parameters.AddWithValue("variantId", variantId);
            await using var reader = await price.ExecuteReaderAsync(cancellationToken);
            Assert.True(await reader.ReadAsync(cancellationToken));
            Assert.Equal(20m, reader.GetDecimal(0));
            Assert.Equal(15m, reader.GetDecimal(1));
        }
        var single = await links.ExecuteAsync([new(first.Id, []), new(second.Id, ["111"])], [Listing(second)], mapped, true, cancellationToken);
        Assert.Equal(0, single.Unavailable);
        var missing = await links.ExecuteAsync([new(first.Id, []), new(second.Id, [])], [], mapped, true, cancellationToken);
        Assert.Equal(1, missing.Unavailable);
        await using var check = new NpgsqlCommand("SELECT in_stock FROM product_variants WHERE id = @variantId", connection);
        check.Parameters.AddWithValue("variantId", variantId);
        Assert.False((bool)(await check.ExecuteScalarAsync(cancellationToken))!);
    }
}
