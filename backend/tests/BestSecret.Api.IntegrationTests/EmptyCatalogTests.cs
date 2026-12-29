using System.Net.Http.Json;
using System.Text.Json;
using BestSecret.Api.IntegrationTests.Infrastructure;

namespace BestSecret.Api.IntegrationTests;

public sealed class EmptyCatalogTests(BestSecretApiFactory factory) : IClassFixture<BestSecretApiFactory>
{
    [Fact]
    public async Task Fresh_database_contains_no_demo_products_or_categories()
    {
        using var client = factory.CreateClient();
        var products = await client.GetFromJsonAsync<JsonElement>("api/v1/products", TestContext.Current.CancellationToken);
        var categories = await client.GetFromJsonAsync<JsonElement>("api/v1/categories", TestContext.Current.CancellationToken);

        Assert.Equal(0, products.GetProperty("totalCount").GetInt32());
        Assert.Empty(products.GetProperty("items").EnumerateArray());
        Assert.Empty(categories.EnumerateArray());
    }
}
