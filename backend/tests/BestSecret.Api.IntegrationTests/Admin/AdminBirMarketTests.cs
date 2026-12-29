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
        var mapped = new Dictionary<string, Guid> { ["111"] = variantId };
        MerchantListing Listing(BirMarketStore store) => new("111", new Uri("https://birmarket.az/product/111-test"), 10, null, store.Name, store.Id);
        var initial = await links.ExecuteAsync([new(first.Id, ["111"]), new(second.Id, ["111"])], [Listing(first), Listing(second)], mapped, true, cancellationToken);
        Assert.Equal(1, initial.Available);
        var single = await links.ExecuteAsync([new(first.Id, []), new(second.Id, ["111"])], [Listing(second)], mapped, true, cancellationToken);
        Assert.Equal(0, single.Unavailable);
        var missing = await links.ExecuteAsync([new(first.Id, []), new(second.Id, [])], [], mapped, true, cancellationToken);
        Assert.Equal(1, missing.Unavailable);
        await using var check = new NpgsqlCommand("SELECT in_stock FROM product_variants WHERE id = @variantId", connection);
        check.Parameters.AddWithValue("variantId", variantId);
        Assert.False((bool)(await check.ExecuteScalarAsync(cancellationToken))!);
    }
}
