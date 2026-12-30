using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;
using BestSecret.Api.Features.Import;
using BestSecret.Categories.Commands;
using BestSecret.Categories.Models;
using BestSecret.Common.Text;
using BestSecret.Products.Commands;
using BestSecret.Products.Models;
using BestSecret.Products.Queries;
using BestSecret.Sql.Migrations;
using NSubstitute;

namespace BestSecret.Api.Tests.Import;

public sealed class CatalogImportCommandTests
{
    private readonly IImportFile _file = Substitute.For<IImportFile>();
    private readonly IImportCatalogQuery _catalog = Substitute.For<IImportCatalogQuery>();
    private readonly IDatabaseMigrator _migrator = Substitute.For<IDatabaseMigrator>();
    private readonly ICreateCategoryCommand _createCategory = Substitute.For<ICreateCategoryCommand>();
    private readonly IGetAdminProductQuery _admin = Substitute.For<IGetAdminProductQuery>();
    private readonly ISaveProductCommand _save = Substitute.For<ISaveProductCommand>();
    private readonly IImportImageDownloader _downloader = Substitute.For<IImportImageDownloader>();
    private readonly CatalogImportCommand _command;
    private readonly ImportCatalogState _state = new([], new Dictionary<string, Guid> { ["men"] = Guid.CreateVersion7() }, []);

    public CatalogImportCommandTests()
    {
        var slugs = Substitute.For<ISlugGenerator>();
        slugs.From(Arg.Any<string?>(), Arg.Any<string>()).Returns(call => call.ArgAt<string?>(0)?.Trim().ToLowerInvariant() ?? string.Empty);
        var categoryValidator = Substitute.For<ICreateCategoryValidator>();
        categoryValidator.Validate(Arg.Any<CreateCategoryModel>()).Returns(new Dictionary<string, string[]>());
        var productValidator = Substitute.For<ISaveProductValidator>();
        productValidator.Validate(Arg.Any<SaveProductModel>()).Returns(new Dictionary<string, string[]>());
        _catalog.QueryAsync().Returns(_state);
        _createCategory.ExecuteAsync(Arg.Any<CreateCategoryModel>()).Returns(_ => Guid.CreateVersion7());
        _command = new CatalogImportCommand(_file, _catalog, _migrator, slugs, categoryValidator, _createCategory, productValidator,
            _admin, _save, new ImportProductMapper(slugs), new ImportImageAddressPolicy(), _downloader, new ImportProductIdentity());
    }

    [Fact]
    public async Task Dry_run_projects_parent_first_and_performs_no_writes_or_downloads()
    {
        Input([
            new CategoryEntry("child", "parent", "Alt", "Child"),
            new CategoryEntry("parent", null, "Əsas", "Parent")
        ], [Entry("new", ["https://cdn.example.com/p.webp"]) with { CategoryKeys = ["child"] }]);

        var report = await _command.ExecuteAsync("catalog.json", true, CancellationToken.None);

        Assert.Equal(1, report.Created);
        Assert.Equal(0, report.Inactive);
        Assert.Equal(0, report.Errors);
        var child = _state.Categories["child"];
        Assert.Equal(_state.Categories["parent"].Id, child.ParentId);
        _migrator.DidNotReceive().Migrate();
        await _createCategory.DidNotReceive().ExecuteAsync(Arg.Any<CreateCategoryModel>());
        await _save.DidNotReceive().ExecuteAsync(Arg.Any<Guid?>(), Arg.Any<SaveProductModel>());
        await _downloader.DidNotReceive().DownloadAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
        await _file.DidNotReceive().WriteReportAsync(Arg.Any<string>(), Arg.Any<ImportReport>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reimport_preserves_variant_identity_does_not_download_unchanged_urls_and_saves_a_priceless_draft()
    {
        var id = Guid.CreateVersion7();
        var variantId = Guid.CreateVersion7();
        const string unchangedUrl = "https://cdn.example.com/p.webp";
        _state.Products["same"] = new ImportedProductReference(id, "same", """["https://cdn.example.com/p.webp"]""");
        _admin.QueryAsync(id).Returns(new AdminProductModel(id, "Fixture", "Ətir", "Perfume", "etir", "perfume",
            null, null, true, true, false, false, 2, "same", [], [],
            [new ProductVariantModel(variantId, "50 ml", null, null, null, null, 25m, null, 0, true, true)], [], default));
        Input([new CategoryEntry("parent", null, "Əsas", "Parent")], [
            Entry("same", [unchangedUrl]),
            Entry("draft", []) with { Variants = [new VariantEntry(null, null, null, null, null, 0, null, false, false)] }
        ]);

        var report = await _command.ExecuteAsync("catalog.json", false, CancellationToken.None);

        Assert.Equal(1, report.Updated);
        Assert.Equal(1, report.Created);
        Assert.Equal(1, report.Inactive);
        await _save.Received(1).ExecuteAsync(id, Arg.Is<SaveProductModel>(model =>
            model.Variants.Count == 1 && model.Variants[0].Id == variantId && model.ImportedImages == null && model.IsFeatured && model.IsActive));
        await _save.Received(1).ExecuteAsync(null, Arg.Is<SaveProductModel>(model =>
            model.ExternalRef == "draft" && !model.IsActive && model.AllowIncompleteImport && model.Variants.Count == 0));
        await _downloader.DidNotReceive().DownloadAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Only_new_skips_existing_references_manual_products_and_duplicates_in_the_same_file()
    {
        var existing = new ImportedProductReference(Guid.CreateVersion7(), "birmarket:1", null, "Lattafa", "Asad", "Asad");
        var manual = new ImportedProductReference(Guid.CreateVersion7(), null, null, "Lattafa", "Khamrah", "Khamrah Eau de Parfum");
        _state.Products["birmarket:1"] = existing;
        _catalog.QueryAsync().Returns(_state with { ExistingProducts = [existing, manual] });
        Input([], [
            Entry("birmarket:1", ["https://cdn.example.com/existing.webp"]),
            Entry("birmarket:2", []) with { Brand = "Lattafa Perfumes", NameAz = "Lattafa Perfumes Khamrah uniseks ətir suyu 100 ml", NameEn = "" },
            Entry("birmarket:3", []) with { Brand = "Lattafa", NameAz = "Khamrah Qahwa", NameEn = "" },
            Entry("birmarket:4", []) with { Brand = "Lattafa Perfumes", NameAz = "Lattafa Khamrah Qahwa 100ml", NameEn = "" },
            Entry("birmarket:3", []) with { Brand = "Lattafa", NameAz = "Khamrah Qahwa", NameEn = "" }
        ]);

        var report = await _command.ExecuteAsync("catalog.json", false, CancellationToken.None, onlyNew: true);

        Assert.Equal(1, report.Created);
        Assert.Equal(4, report.Skipped);
        Assert.Equal(0, report.Updated);
        Assert.Equal(0, report.Errors);
        await _save.Received(1).ExecuteAsync(null, Arg.Is<SaveProductModel>(model => model.ExternalRef == "birmarket:3"));
        await _save.DidNotReceive().ExecuteAsync(Arg.Is<Guid?>(id => id.HasValue), Arg.Any<SaveProductModel>());
        await _downloader.DidNotReceive().DownloadAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>());
        await _admin.DidNotReceive().QueryAsync(Arg.Any<Guid>());
    }

    [Fact]
    public async Task A_failed_image_download_skips_only_its_product_and_closes_previous_streams()
    {
        var first = new MemoryStream([1, 2, 3]);
        _downloader.DownloadAsync(new Uri("https://cdn.example.com/one.webp"), Arg.Any<CancellationToken>()).Returns(first);
        _downloader.DownloadAsync(new Uri("https://cdn.example.com/missing.webp"), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Stream>(new HttpRequestException("Unavailable")));
        Input([new CategoryEntry("parent", null, "Əsas", "Parent")],
            [Entry("failed", ["https://cdn.example.com/one.webp", "https://cdn.example.com/missing.webp"]), Entry("next", [])]);

        var report = await _command.ExecuteAsync("catalog.json", false, CancellationToken.None);

        Assert.Equal(1, report.Errors);
        Assert.Equal(1, report.Created);
        Assert.False(first.CanRead);
        await _save.Received(1).ExecuteAsync(null, Arg.Is<SaveProductModel>(model => model.ExternalRef == "next"));
        await _save.DidNotReceive().ExecuteAsync(Arg.Any<Guid?>(), Arg.Is<SaveProductModel>(model => model.ExternalRef == "failed"));
    }

    [Fact]
    public async Task Automatic_import_publishes_with_one_image_and_reports_the_failed_link()
    {
        var good = "https://cdn.example.com/good.webp";
        var missing = "https://cdn.example.com/missing.webp";
        var first = new MemoryStream([1, 2, 3]);
        _downloader.DownloadAsync(new Uri(good), Arg.Any<CancellationToken>()).Returns(first);
        _downloader.DownloadAsync(new Uri(missing), Arg.Any<CancellationToken>()).Returns(
            Task.FromException<Stream>(new HttpRequestException("Missing", null, System.Net.HttpStatusCode.NotFound)));
        var catalog = new CatalogFile([new CategoryEntry("parent", null, "Category", "Category")],
            [Entry("birmarket:1", [good, missing]) with { IsActive = true }]);
        var report = await _command.ExecuteAsync(catalog, CancellationToken.None);

        Assert.Equal(1, report.Created);
        var item = Assert.Single(report.Items, item => item.Kind == "product");
        Assert.Equal("image", item.FailureStage);
        Assert.Equal(404, item.HttpStatus);
        Assert.Equal([missing], item.FailedImageUrls);
        Assert.Contains(missing, Assert.Single(item.Messages));
        await _save.Received(1).ExecuteAsync(null, Arg.Is<SaveProductModel>(model => model.IsActive &&
            model.ImportedImages != null && model.ImportedImages.Urls.Count == 1 && model.ImportedImages.Urls.Contains(good)));
        Assert.False(first.CanRead);
    }

    [Fact]
    public async Task Automatic_import_does_not_publish_product_without_any_image()
    {
        var catalog = new CatalogFile([new CategoryEntry("parent", null, "Category", "Category")],
            [Entry("birmarket:1", []) with { IsActive = true }]);
        var report = await _command.ExecuteAsync(catalog, CancellationToken.None);
        Assert.Equal(1, report.Errors);
        await _save.DidNotReceive().ExecuteAsync(Arg.Any<Guid?>(), Arg.Any<SaveProductModel>());
    }

    [Fact]
    public async Task Automatic_repair_appends_missing_images_without_overwriting_existing_variants()
    {
        var id = Guid.CreateVersion7();
        var variantId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();
        var audience = _state.Audiences["men"];
        const string good = "https://cdn.example.com/good.webp";
        const string next = "https://cdn.example.com/next.webp";
        _state.Products["birmarket:1"] = new ImportedProductReference(id, "birmarket:1", """["https://cdn.example.com/good.webp"]""");
        _admin.QueryAsync(id).Returns(new AdminProductModel(id, "Fixture", "Custom", "Custom", "custom", "custom", null, null,
            true, false, false, false, 0, "birmarket:1", [categoryId], [audience],
            [new ProductVariantModel(variantId, "50 ml", null, null, null, null, 25m, null, 0, true, true)],
            [new ProductImageModel(Guid.CreateVersion7(), "products/existing", null, null, 400, 400)], default));
        _downloader.DownloadAsync(new Uri(next), Arg.Any<CancellationToken>()).Returns(new MemoryStream([1, 2, 3]));
        var catalog = new CatalogFile([new CategoryEntry("parent", null, "Category", "Category")],
            [Entry("birmarket:1", [good, next]) with { IsActive = true }]);
        var report = await _command.ExecuteAsync(catalog, CancellationToken.None);
        Assert.Equal(1, report.Updated);
        await _downloader.DidNotReceive().DownloadAsync(new Uri(good), Arg.Any<CancellationToken>());
        await _save.Received(1).ExecuteAsync(id, Arg.Is<SaveProductModel>(model => model.NameAz == "Custom" &&
            model.Variants[0].Id == variantId && model.ImportedImages != null && model.ImportedImages.Append &&
            model.ImportedImages.Urls.Count == 1 && model.ImportedImages.Urls.Contains(next)));
    }

    private ProductEntry Entry(string key, ImmutableList<string> urls) =>
        new(key, "Fixture", "Ətir", "Perfume", null, null, null, false, false, false,
            ["parent"], ["men"], urls, [new VariantEntry("50 ml", null, null, null, null, 30m, null, true, true)]);

    private void Input(ImmutableList<CategoryEntry> categories, ImmutableList<ProductEntry> products) =>
        _file.ReadAsync("catalog.json", CancellationToken.None).Returns(new ImportInput(new CatalogFile(categories, products), []));
}
