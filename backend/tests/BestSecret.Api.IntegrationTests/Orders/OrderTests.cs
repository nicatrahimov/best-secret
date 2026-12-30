using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BestSecret.Api.IntegrationTests.Infrastructure;
using BestSecret.Orders.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace BestSecret.Api.IntegrationTests.Orders;

public sealed class OrderTests(BestSecretApiFactory factory) : IClassFixture<BestSecretApiFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;
    private readonly TestCatalog _catalog = new(factory);

    [Fact]
    public async Task An_order_is_saved_as_the_catalog_prices_it_and_leaves_unavailable_lines_out()
    {
        var (product, variant) = await ProductAsync(100, 80);
        var (_, soldOut) = await ProductAsync(50, inStock: false);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("api/v1/orders", new
        {
            clientKey = Guid.CreateVersion7(),
            lines = new[] { new { variantId = variant, quantity = 2 }, new { variantId = soldOut, quantity = 1 } },
            phone = "050 123 45 67",
            language = "az",
            expectedTotal = 160m
        }, _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await FindAsync(await NumberAsync(response));
        Assert.Equal(("new", "+994501234567", "az", "AZN"), (order.Status, order.Phone, order.Language, order.CurrencyCode));
        Assert.Equal((200m, 40m, 160m), (order.Subtotal, order.Savings, order.Total));
        var line = Assert.Single(order.Lines);
        Assert.Equal((100m, 80m, 20, 2, 160m), (line.Price, line.SalePrice, line.DiscountPercent, line.Quantity, line.LineTotal));

        // Old orders must survive catalog changes.
        using var admin = await factory.CreateAdminClientAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"api/v1/admin/products/{product}", _ct)).StatusCode);
        Assert.Equal(line, Assert.Single((await FindAsync(order.Number)).Lines));
    }

    [Fact]
    public async Task Simultaneous_repeats_create_one_order()
    {
        var (_, variant) = await ProductAsync(30);
        var key = Guid.CreateVersion7();
        using var client = factory.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PostAsync(client, key, variant, 1, 30)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var numbers = await Task.WhenAll(responses.Select(NumberAsync));
        Assert.Single(numbers.Distinct());
        Assert.Single((await FindAsync(numbers[0])).Lines);
    }

    [Fact]
    public async Task A_phone_added_later_goes_to_the_same_order()
    {
        var (_, variant) = await ProductAsync(30);
        var key = Guid.CreateVersion7();
        using var client = factory.CreateClient();
        var number = await NumberAsync(await PostAsync(client, key, variant, 1, 30));
        Assert.Null((await FindAsync(number)).Phone);

        Assert.Equal(number, await NumberAsync(await PostAsync(client, key, variant, 1, 30, "0551112233")));

        Assert.Equal("+994551112233", (await FindAsync(number)).Phone);
    }

    [Fact]
    public async Task Conflicts_and_invalid_requests_are_refused()
    {
        var (_, variant) = await ProductAsync(30);
        var (_, soldOut) = await ProductAsync(30, inStock: false);
        var key = Guid.CreateVersion7();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, key, variant, 1, 30)).StatusCode);

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(client, key, variant, 2, 60)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(client, Guid.CreateVersion7(), variant, 1, 29)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(client, Guid.CreateVersion7(), soldOut, 1, 0)).StatusCode);
        var badPhone = await PostAsync(client, Guid.CreateVersion7(), variant, 1, 30, "123");
        Assert.Equal(HttpStatusCode.BadRequest, badPhone.StatusCode);
        Assert.Contains("\"phone\"", await badPhone.Content.ReadAsStringAsync(_ct));
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(client, Guid.CreateVersion7(), variant, 0, 0)).StatusCode);
    }

    [Fact]
    public async Task An_admin_finds_an_order_and_changes_its_status()
    {
        var (_, variant) = await ProductAsync(30);
        var key = Guid.CreateVersion7();
        using var client = factory.CreateClient();
        var number = await NumberAsync(await PostAsync(client, key, variant, 3, 90, "0707778899"));
        using var admin = await factory.CreateAdminClientAsync();

        foreach (var search in new[] { number.ToString(), "070 777 88 99", "+99470777" })
        {
            var item = Assert.Single((await PageAsync(admin, $"search={Uri.EscapeDataString(search)}")).Items);
            Assert.Equal((number, "new", 3, 90m), (item.Number, item.Status, item.ItemCount, item.Total));
        }

        var id = (await FindAsync(number)).Id;
        var before = await NewCountAsync(admin);
        Assert.Equal(HttpStatusCode.NoContent, (await SetStatusAsync(admin, id, "cancelled")).StatusCode);
        Assert.Equal(before - 1, await NewCountAsync(admin));
        Assert.Contains((await PageAsync(admin, "status=cancelled")).Items, item => item.Id == id);
        Assert.DoesNotContain((await PageAsync(admin, "status=new&pageSize=100")).Items, item => item.Id == id);
        // The shopper sends the same cart again: the cancelled order must not come back.
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(client, key, variant, 3, 90)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await SetStatusAsync(admin, id, "unknown")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetStatusAsync(admin, Guid.CreateVersion7(), "new")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"api/v1/admin/orders/{Guid.CreateVersion7()}", _ct)).StatusCode);
    }

    [Fact]
    public async Task Too_many_orders_from_one_address_are_refused()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration(
            (_, configuration) => configuration.AddInMemoryCollection([new("Orders:RequestsPerMinute", "2")])));
        using var client = limited.CreateClient();
        var variant = Guid.CreateVersion7();

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(client, Guid.CreateVersion7(), variant, 1, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(client, Guid.CreateVersion7(), variant, 1, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await PostAsync(client, Guid.CreateVersion7(), variant, 1, 0)).StatusCode);
    }

    private async Task<(Guid Product, Guid Variant)> ProductAsync(decimal price, decimal? sale = null, bool inStock = true)
    {
        var category = await _catalog.CategoryAsync($"Orders {Guid.NewGuid():N}");
        var product = await _catalog.ProductAsync("Dior", $"Order test {Guid.NewGuid():N}", category, price: price, sale: sale, inStock: inStock);
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(_ct);
        await using var command = new NpgsqlCommand("SELECT id FROM product_variants WHERE product_id = @product", connection);
        command.Parameters.AddWithValue("product", product);

        return (product, (Guid)(await command.ExecuteScalarAsync(_ct))!);
    }

    private Task<HttpResponseMessage> PostAsync(
        HttpClient client, Guid clientKey, Guid variantId, int quantity, decimal expectedTotal, string? phone = null) =>
        client.PostAsJsonAsync(
            "api/v1/orders",
            new { clientKey, lines = new[] { new { variantId, quantity } }, phone, language = "az", expectedTotal },
            _ct);

    private async Task<long> NumberAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(_ct)).GetProperty("number").GetInt64();

    private async Task<OrderDetailModel> FindAsync(long number)
    {
        using var admin = await factory.CreateAdminClientAsync();
        var item = Assert.Single((await PageAsync(admin, $"search={number}")).Items);

        return (await admin.GetFromJsonAsync<OrderDetailModel>($"api/v1/admin/orders/{item.Id}", _ct))!;
    }

    private async Task<OrderPageModel> PageAsync(HttpClient admin, string query) =>
        (await admin.GetFromJsonAsync<OrderPageModel>($"api/v1/admin/orders?{query}", _ct))!;

    private async Task<int> NewCountAsync(HttpClient admin) =>
        (await admin.GetFromJsonAsync<JsonElement>("api/v1/admin/orders/new-count", _ct)).GetProperty("count").GetInt32();

    private Task<HttpResponseMessage> SetStatusAsync(HttpClient admin, Guid id, string status) =>
        admin.PatchAsJsonAsync($"api/v1/admin/orders/{id}/status", new { status }, _ct);
}
