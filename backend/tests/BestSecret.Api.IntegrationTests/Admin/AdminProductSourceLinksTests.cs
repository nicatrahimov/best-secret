using System.Net.Http.Json;
using System.Reflection;
using BestSecret.Api.IntegrationTests.Infrastructure;
using BestSecret.Products.Models;
using Npgsql;

namespace BestSecret.Api.IntegrationTests.Admin;

public sealed class AdminProductSourceLinksTests(BestSecretApiFactory factory) : IClassFixture<BestSecretApiFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;
    private readonly TestCatalog _catalog = new(factory);

    [Fact]
    public async Task Admin_sees_the_birmarket_link_of_an_imported_product()
    {
        var linked = await ProductAsync("birmarket:431385");
        var unlinked = await ProductAsync("birmarket:777");
        var own = await ProductAsync(null);
        await ExecuteAsync(
            """
            INSERT INTO birmarket_source_links (store_id, source_id, variant_id, product_url, is_present)
            SELECT s.id, '431385', v.id, 'https://birmarket.az/product/431385-khamrah', s.merchant_key = '15647'
            FROM birmarket_stores s CROSS JOIN product_variants v WHERE v.product_id = @id
            """, linked);

        using var admin = await factory.CreateAdminClientAsync();
        var page = await admin.GetFromJsonAsync<AdminProductPageModel>("api/v1/admin/products?pageSize=100", _ct);
        var urls = page!.Items.ToDictionary(item => item.Id, item => item.SourceUrl);
        Assert.Equal("https://birmarket.az/product/431385-khamrah", urls[linked]);
        Assert.Equal("https://birmarket.az/product/777", urls[unlinked]);
        Assert.Null(urls[own]);

        Assert.Equal(
            new ProductSourceLinkModel("https://birmarket.az/product/431385-khamrah", "Bestsecret, TREND", "100 ml", true),
            Assert.Single(await LinksAsync(admin, linked)));
        Assert.Equal(
            new ProductSourceLinkModel("https://birmarket.az/product/777", null, null, false),
            Assert.Single(await LinksAsync(admin, unlinked)));
        Assert.Empty(await LinksAsync(admin, own));
    }

    [Fact]
    public async Task The_migration_removes_only_the_small_copies()
    {
        var copied = await ProductAsync("birmarket:1");
        await ImagesAsync(copied, ("https://i.az/1680/a.jpg", 1600), ("https://i.az/1680/b.jpg", 200), ("https://i.az/280/a.jpg", 280));
        // Without a large twin the small image is the only one.
        var onlySmall = await ProductAsync("birmarket:2");
        await ImagesAsync(onlySmall, ("https://i.az/280/c.jpg", 280));
        // An admin already deleted one imported image, so the positions no longer tell which is which.
        var edited = await ProductAsync("birmarket:3");
        await ImagesAsync(edited, ("https://i.az/1680/d.jpg", 1600), ("https://i.az/280/d.jpg", 280));
        await ExecuteAsync("DELETE FROM product_images WHERE product_id = @id AND width = 280", edited);
        await ExecuteAsync(
            """
            INSERT INTO birmarket_source_links (store_id, source_id, variant_id)
            SELECT s.id, '1', v.id FROM birmarket_stores s, product_variants v WHERE v.product_id = @id AND s.merchant_key = '15647'
            """, copied);

        await RunMigrationAsync();

        Assert.Equal("1600,200", await ScalarAsync(WidthsSql, copied));
        Assert.Equal("280", await ScalarAsync(WidthsSql, onlySmall));
        Assert.Equal("1600", await ScalarAsync(WidthsSql, edited));
        Assert.Equal("https://i.az/1680/a.jpg,https://i.az/1680/b.jpg", await ScalarAsync(UrlsSql, copied));
        Assert.Equal("https://i.az/280/c.jpg", await ScalarAsync(UrlsSql, onlySmall));
        Assert.Equal("https://i.az/1680/d.jpg", await ScalarAsync(UrlsSql, edited));
        Assert.Equal("https://birmarket.az/product/1", await ScalarAsync(
            "SELECT l.product_url FROM birmarket_source_links l JOIN product_variants v ON v.id = l.variant_id WHERE v.product_id = @id", copied));
    }

    private const string WidthsSql = "SELECT string_agg(width::text, ',' ORDER BY sort_order) FROM product_images WHERE product_id = @id";
    private const string UrlsSql = "SELECT array_to_string(import_image_urls, ',') FROM products WHERE id = @id";

    private async Task<Guid> ProductAsync(string? externalRef)
    {
        var category = await _catalog.CategoryAsync($"Links {Guid.NewGuid():N}");
        var product = await _catalog.ProductAsync("Dior", $"Link test {Guid.NewGuid():N}", category);
        if (externalRef is not null) await ExecuteAsync($"UPDATE products SET external_ref = '{externalRef}' WHERE id = @id", product);

        return product;
    }

    private async Task ImagesAsync(Guid product, params (string Url, int Size)[] images)
    {
        for (var index = 0; index < images.Length; index++)
        {
            await ExecuteAsync(
                $"""
                INSERT INTO product_images (id, product_id, sort_order, file_key, width, height, is_imported)
                VALUES (uuidv7(), @id, {index}, 'key', {images[index].Size}, {images[index].Size}, true)
                """, product);
        }

        await ExecuteAsync($"UPDATE products SET import_image_urls = '{{{string.Join(',', images.Select(image => image.Url))}}}' WHERE id = @id", product);
    }

    private async Task<IEnumerable<ProductSourceLinkModel>> LinksAsync(HttpClient admin, Guid product) =>
        (await admin.GetFromJsonAsync<AdminProductModel>($"api/v1/admin/products/{product}", _ct))!.SourceLinks;

    private async Task RunMigrationAsync()
    {
        var assembly = Assembly.Load("BestSecret.Sql.Implementation");
        var name = assembly.GetManifestResourceNames().Single(resource => resource.EndsWith("0010_birmarket_product_links.sql", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        await ExecuteAsync(await reader.ReadToEndAsync(_ct), null);
    }

    private async Task ExecuteAsync(string sql, Guid? id)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(_ct);
        await using var command = new NpgsqlCommand(sql, connection);
        if (id is { } value) command.Parameters.AddWithValue("id", value);
        await command.ExecuteNonQueryAsync(_ct);
    }

    private async Task<object?> ScalarAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(_ct);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);

        return await command.ExecuteScalarAsync(_ct);
    }
}
