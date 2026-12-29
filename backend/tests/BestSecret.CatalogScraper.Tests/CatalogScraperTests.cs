using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Api.Features.Import;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BestSecret.CatalogScraper.Tests;

public sealed class CatalogScraperTests
{
    private readonly IBirMarketClient _client = Substitute.For<IBirMarketClient>();
    private readonly IBirMarketParser _parser = Substitute.For<IBirMarketParser>();
    private readonly Merchant _first = new("Bestsecret", new Uri("https://birmarket.az/merchant/15647-bestsecret"));
    private readonly Merchant _second = new("TREND", new Uri("https://birmarket.az/merchant/16289-trend"));

    [Fact]
    public async Task Fetches_all_pages_uses_first_merchant_and_skips_existing_external_refs_before_details()
    {
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        var one = Listing("1", _first.Name, 10m);
        var two = Listing("2", _first.Name, 20m);
        var three = Listing("3", _second.Name, 30m);
        var pageTwo = new Uri(_first.CatalogUrl + "?page=2");
        _client.GetAsync(_first.CatalogUrl, token).Returns("first");
        _client.GetAsync(pageTwo, token).Returns("second");
        _client.GetAsync(_second.CatalogUrl, token).Returns("trend");
        _parser.ParseCatalog("first", _first).Returns(new MerchantPage([one], 2));
        _parser.ParseCatalog("second", _first).Returns(new MerchantPage([two], 2));
        _parser.ParseCatalog("trend", _second).Returns(new MerchantPage([one with { Merchant = _second.Name, Price = 5m }, three], 1));
        _client.GetAsync(one.ProductUrl, token).Returns("one");
        _client.GetAsync(three.ProductUrl, token).Returns("three");
        _parser.ParseProduct("one", one.ProductUrl).Returns(new ProductDetails("One", "Brand", null, []));
        _parser.ParseProduct("three", three.ProductUrl).Returns(new ProductDetails("Three", "Brand", null, []));

        var scraper = new BestSecret.Api.Features.Import.BirMarket.CatalogScraper(_client, _parser, new ProductEntryMapper(), new ProductBatchMerger(new ImportProductIdentity()), NullLogger<BestSecret.Api.Features.Import.BirMarket.CatalogScraper>.Instance);
        var result = await scraper.FetchAsync([_first, _second], 10, new HashSet<string> { "birmarket:2" }, token);

        Assert.Equal(4, result.Listings);
        Assert.Equal(1, result.DuplicateListings);
        Assert.Equal(1, result.ExistingReferences);
        Assert.Equal(2, result.Catalog.Products.Count);
        Assert.Empty(result.Issues);
        Assert.Equal(10m, result.Catalog.Products[0].Variants[0].Price);
        await _client.DidNotReceive().GetAsync(two.ProductUrl, token);
    }

    [Fact]
    public async Task Empty_catalog_fails_instead_of_silently_importing_nothing()
    {
        _client.GetAsync(_first.CatalogUrl, CancellationToken.None).Returns("empty");
        _parser.ParseCatalog("empty", _first).Returns(new MerchantPage([], 1));
        var scraper = new BestSecret.Api.Features.Import.BirMarket.CatalogScraper(_client, _parser, new ProductEntryMapper(), new ProductBatchMerger(new ImportProductIdentity()), NullLogger<BestSecret.Api.Features.Import.BirMarket.CatalogScraper>.Instance);
        await Assert.ThrowsAsync<InvalidDataException>(() => scraper.FetchAsync([_first], 10, new HashSet<string>(), CancellationToken.None));
    }

    private MerchantListing Listing(string id, string merchant, decimal price) =>
        new(id, new Uri($"https://birmarket.az/product/{id}-test"), price, null, merchant);
}
