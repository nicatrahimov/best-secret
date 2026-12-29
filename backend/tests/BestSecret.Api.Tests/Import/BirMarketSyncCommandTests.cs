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
}
