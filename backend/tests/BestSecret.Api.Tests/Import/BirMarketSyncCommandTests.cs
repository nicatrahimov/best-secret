using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;
using BestSecret.Api.Features.Import;
using BestSecret.Api.Features.Import.BirMarket;
using NSubstitute;

namespace BestSecret.Api.Tests.Import;

public sealed class BirMarketSyncCommandTests
{
    private readonly IGetBirMarketStoresQuery _stores = Substitute.For<IGetBirMarketStoresQuery>();
    private readonly IBirMarketSourceLinks _links = Substitute.For<IBirMarketSourceLinks>();
    private readonly ICatalogScraper _scraper = Substitute.For<ICatalogScraper>();
    private readonly ICatalogImportCommand _importer = Substitute.For<ICatalogImportCommand>();
    private readonly IBirMarketVariantMapper _mapper = Substitute.For<IBirMarketVariantMapper>();
    private readonly BirMarketStore _active = new(Guid.CreateVersion7(), "Enabled", "https://birmarket.az/merchant/1-enabled", true);
    private readonly BirMarketStore _inactive = new(Guid.CreateVersion7(), "Disabled", "https://birmarket.az/merchant/2-disabled", false);

    public BirMarketSyncCommandTests()
    {
        _stores.QueryAsync().Returns([_active, _inactive]);
        _links.QueryAsync().Returns([]);
    }

    [Fact]
    public async Task Complete_snapshot_imports_and_updates_only_active_store()
    {
        var result = new ScrapeResult(new CatalogFile([], []), 1, 0, 0, [], [])
        { IsComplete = true, Snapshots = [new MerchantSnapshot(_active.Id, ["1"]) ] };
        _scraper.FetchAsync(Arg.Any<ImmutableList<Merchant>>(), 500, Arg.Any<IReadOnlySet<string>>(), CancellationToken.None).Returns(result);
        _importer.ExecuteAsync(result.Catalog, CancellationToken.None).Returns(new ImportReport(false, []));
        _mapper.ExecuteAsync(result.SourceEntries, Arg.Any<Dictionary<string, Guid>>(), CancellationToken.None)
            .Returns(new BirMarketMappingResult([], 0, 0, []));
        _links.ExecuteAsync(result.Snapshots, result.AllListings, Arg.Any<IReadOnlyDictionary<string, Guid>>(), true, CancellationToken.None)
            .Returns(new BirMarketStockResult(1, 1, true));
        var outcome = await Command().ExecuteAsync(CancellationToken.None);
        Assert.Equal(1, outcome.Stores);
        Assert.Equal(1, outcome.UnavailableVariants);
        await _scraper.Received(1).FetchAsync(Arg.Is<ImmutableList<Merchant>>(list => list.Count == 1 && list[0].Id == _active.Id),
            500, Arg.Any<IReadOnlySet<string>>(), CancellationToken.None);
    }

    [Fact]
    public async Task Incomplete_snapshot_never_imports_or_marks_products_missing()
    {
        _scraper.FetchAsync(Arg.Any<ImmutableList<Merchant>>(), 500, Arg.Any<IReadOnlySet<string>>(), CancellationToken.None)
            .Returns(new ScrapeResult(new CatalogFile([], []), 0, 0, 0, [], []));
        await Assert.ThrowsAsync<InvalidDataException>(() => Command().ExecuteAsync(CancellationToken.None));
        await _importer.DidNotReceive().ExecuteAsync(Arg.Any<CatalogFile>(), Arg.Any<CancellationToken>());
        await _links.DidNotReceive().ExecuteAsync(Arg.Any<ImmutableList<MerchantSnapshot>>(), Arg.Any<ImmutableList<MerchantListing>>(),
            Arg.Any<IReadOnlyDictionary<string, Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    private BirMarketSyncCommand Command() => new(_stores, _links, _scraper, _importer, _mapper);

    [Fact]
    public async Task Saved_draft_warnings_are_reported_without_blocking_stock_and_duplicates_are_ignored()
    {
        var result = new ScrapeResult(new CatalogFile([], []), 1, 0, 0, [], [])
        { IsComplete = true, Snapshots = [new MerchantSnapshot(_active.Id, ["1"])] };
        _scraper.FetchAsync(Arg.Any<ImmutableList<Merchant>>(), 500, Arg.Any<IReadOnlySet<string>>(), CancellationToken.None).Returns(result);
        _importer.ExecuteAsync(result.Catalog, CancellationToken.None).Returns(new ImportReport(false,
        [
            new ImportItemResult("product", "birmarket:1", "created", true, ["Missing category"]),
            new ImportItemResult("product", "birmarket:2", "skipped", false, ["Product already exists"])
        ]));
        _mapper.ExecuteAsync(result.SourceEntries, Arg.Any<Dictionary<string, Guid>>(), CancellationToken.None)
            .Returns(new BirMarketMappingResult([], 0, 0, []));
        _links.ExecuteAsync(result.Snapshots, result.AllListings, Arg.Any<IReadOnlyDictionary<string, Guid>>(), true, CancellationToken.None)
            .Returns(new BirMarketStockResult(0, 0, true));

        var outcome = await Command().ExecuteAsync(CancellationToken.None);
        Assert.True(outcome.AbsenceApplied);
        Assert.Equal(["birmarket:1: Missing category"], outcome.Issues);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public async Task Only_a_listing_that_cannot_be_matched_withholds_missing_updates(bool importFails, bool detailsFail, bool allowed)
    {
        var result = new ScrapeResult(new CatalogFile([], []), 1, 0, 0,
            detailsFail ? [new ScrapeIssue("https://birmarket.az/product/1-test", "Not found") { SourceId = "1" }] : [], [])
        { IsComplete = true, Snapshots = [new MerchantSnapshot(_active.Id, ["1"])] };
        _scraper.FetchAsync(Arg.Any<ImmutableList<Merchant>>(), 500, Arg.Any<IReadOnlySet<string>>(), CancellationToken.None).Returns(result);
        _importer.ExecuteAsync(result.Catalog, CancellationToken.None).Returns(new ImportReport(false,
            importFails ? [new ImportItemResult("product", "birmarket:1", "error", true, ["At least one valid product image is required."])] : []));
        _mapper.ExecuteAsync(result.SourceEntries, Arg.Any<Dictionary<string, Guid>>(), CancellationToken.None)
            .Returns(new BirMarketMappingResult([], 0, 0, allowed ? [] : ["Could not uniquely map variant: birmarket:1."]));
        _links.ExecuteAsync(result.Snapshots, result.AllListings, Arg.Any<IReadOnlyDictionary<string, Guid>>(), Arg.Any<bool>(), CancellationToken.None)
            .Returns(call => new BirMarketStockResult(0, 0, call.ArgAt<bool>(3)));

        var outcome = await Command().ExecuteAsync(CancellationToken.None);

        Assert.Equal(allowed, outcome.AbsenceApplied);
        Assert.Equal(allowed ? 1 : 2, outcome.Issues.Count);
    }

    [Fact]
    public async Task Retry_fetches_only_pending_sources_and_never_marks_unrelated_stock_missing()
    {
        var failures = Substitute.For<IBirMarketImportFailures>();
        var listing = new MerchantListing("1", new Uri("https://birmarket.az/product/1-test"), 10, null, _active.Name, _active.Id);
        var other = listing with { ProductId = "2", ProductUrl = new Uri("https://birmarket.az/product/2-test") };
        failures.QueryAsync().Returns([new BirMarketFailedImport("1", listing.ProductUrl.AbsoluteUri, null, _active.Name,
            "image", "Failed", 404, 1, DateTime.UtcNow, DateTime.UtcNow)]);
        failures.QueryRepairReferencesAsync().Returns([]);
        var result = new ScrapeResult(new CatalogFile([], []), 2, 0, 0, [], [])
        { IsComplete = true, Snapshots = [new MerchantSnapshot(_active.Id, ["1", "2"])], AllListings = [listing, other] };
        _scraper.FetchSelectedAsync(Arg.Any<ImmutableList<Merchant>>(), 500, Arg.Any<IReadOnlySet<string>>(), CancellationToken.None).Returns(result);
        _importer.ExecuteAsync(result.Catalog, CancellationToken.None).Returns(new ImportReport(false, []));
        _mapper.ExecuteAsync(result.SourceEntries, Arg.Any<Dictionary<string, Guid>>(), CancellationToken.None)
            .Returns(new BirMarketMappingResult([], 0, 0, []));
        _links.ExecuteAsync(result.Snapshots, Arg.Any<ImmutableList<MerchantListing>>(), Arg.Any<IReadOnlyDictionary<string, Guid>>(), false, CancellationToken.None)
            .Returns(new BirMarketStockResult(0, 0, false));
        var outcome = await new BirMarketSyncCommand(_stores, _links, _scraper, _importer, _mapper, failures).RetryAsync(CancellationToken.None);
        Assert.True(outcome.RetryOnly);
        Assert.Equal(1, outcome.Listings);
        await _scraper.Received(1).FetchSelectedAsync(Arg.Any<ImmutableList<Merchant>>(), 500,
            Arg.Is<IReadOnlySet<string>>(ids => ids.Count == 1 && ids.Contains("1")), CancellationToken.None);
        await _links.Received(1).ExecuteAsync(result.Snapshots,
            Arg.Is<ImmutableList<MerchantListing>>(items => items.Count == 1 && items[0].ProductId == "1"),
            Arg.Any<IReadOnlyDictionary<string, Guid>>(), false, CancellationToken.None);
    }

    [Fact]
    public async Task Retry_carries_forward_missing_images_from_merged_products()
    {
        const string missing = "https://cdn.example.com/other-store-image.webp";
        const string current = "https://cdn.example.com/current-image.webp";
        var failures = Substitute.For<IBirMarketImportFailures>();
        var listing = new MerchantListing("1", new Uri("https://birmarket.az/product/1-test"), 10, null, _active.Name, _active.Id);
        failures.QueryAsync().Returns([new BirMarketFailedImport("1", listing.ProductUrl.AbsoluteUri, "Fixture", _active.Name,
            "image", "Failed", 404, 1, DateTime.UtcNow, DateTime.UtcNow, [missing])]);
        failures.QueryRepairReferencesAsync().Returns([]);
        var entry = new ProductEntryMapper().Map(listing, new ProductDetails("Fixture", "Brand", null, [current]));
        var result = new ScrapeResult(new CatalogFile([], [entry]), 1, 0, 0, [], [listing])
        { IsComplete = true, Snapshots = [new MerchantSnapshot(_active.Id, ["1"])], AllListings = [listing], SourceEntries = [entry] };
        _scraper.FetchSelectedAsync(Arg.Any<ImmutableList<Merchant>>(), 500, Arg.Any<IReadOnlySet<string>>(), CancellationToken.None).Returns(result);
        _importer.ExecuteAsync(Arg.Any<CatalogFile>(), CancellationToken.None).Returns(new ImportReport(false, []));
        _mapper.ExecuteAsync(result.SourceEntries, Arg.Any<Dictionary<string, Guid>>(), CancellationToken.None)
            .Returns(new BirMarketMappingResult([], 0, 0, []));
        _links.ExecuteAsync(result.Snapshots, Arg.Any<ImmutableList<MerchantListing>>(), Arg.Any<IReadOnlyDictionary<string, Guid>>(), false, CancellationToken.None)
            .Returns(new BirMarketStockResult(0, 0, false));

        await new BirMarketSyncCommand(_stores, _links, _scraper, _importer, _mapper, failures).RetryAsync(CancellationToken.None);

        await _importer.Received(1).ExecuteAsync(Arg.Is<CatalogFile>(catalog => catalog.Products[0].ImageUrls.Contains(missing) &&
            catalog.Products[0].ImageUrls.Contains(current)), CancellationToken.None);
    }
}
