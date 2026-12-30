using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BestSecret.Api.Features.Admin.Products.Requests;
using BestSecret.Api.IntegrationTests.Infrastructure;
using BestSecret.Products.Models;

namespace BestSecret.Api.IntegrationTests.Admin;

public sealed class AdminBulkEditTests(BestSecretApiFactory factory) : IClassFixture<BestSecretApiFactory>
{
    [Fact]
    public async Task Bulk_edit_replaces_assignments_and_activates_products()
    {
        var ct = TestContext.Current.CancellationToken;
        var catalog = new TestCatalog(factory);
        var oldCategory = await catalog.CategoryAsync("Original bulk category");
        var newCategory = await catalog.CategoryAsync("Replacement bulk category");
        var first = await catalog.ProductAsync("BulkBrand", "First", oldCategory, active: false);
        var second = await catalog.ProductAsync("BulkBrand", "Second", oldCategory, active: false);
        var audience = await catalog.AudienceIdAsync("men");
        var change = new BulkEditProductsRequest
        {
            ProductIds = [first, second], IsActive = true, CategoryId = newCategory, AudienceId = audience,
            ReplaceCategories = true, ReplaceAudiences = true
        };
        using var client = await factory.CreateAdminClientAsync();
        var response = await client.PatchAsJsonAsync("api/v1/admin/products/bulk", change, ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("updated").GetInt32());
        foreach (var id in change.ProductIds)
        {
            var product = await client.GetFromJsonAsync<AdminProductModel>($"api/v1/admin/products/{id}", ct);
            Assert.NotNull(product);
            Assert.True(product.IsActive);
            Assert.Equal([newCategory], product.CategoryIds);
            Assert.Equal([audience], product.AudienceIds);
        }
    }

    [Fact]
    public async Task Incomplete_product_prevents_partial_activation()
    {
        var ct = TestContext.Current.CancellationToken;
        var catalog = new TestCatalog(factory);
        var category = await catalog.CategoryAsync("Bulk validation category");
        var complete = await catalog.ProductAsync("ValidationBrand", "Complete", category, active: false);
        var incomplete = await catalog.SaveProductAsync(null, new SaveProductModel(
            "ValidationBrand", "", "Incomplete", null, null, null, null, false, false, false, false, 0, null,
            [], [], [new SaveVariantModel(null, null, null, null, null, null, 10m, null, true, true)]));
        using var client = await factory.CreateAdminClientAsync();
        var response = await client.PatchAsJsonAsync("api/v1/admin/products/bulk",
            new BulkEditProductsRequest { ProductIds = [complete, incomplete], IsActive = true }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var product = await client.GetFromJsonAsync<AdminProductModel>($"api/v1/admin/products/{complete}", ct);
        Assert.NotNull(product);
        Assert.False(product.IsActive);
    }
}
