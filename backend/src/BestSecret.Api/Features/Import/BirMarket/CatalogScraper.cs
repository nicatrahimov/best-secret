using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class CatalogScraper(IBirMarketClient client, IBirMarketParser parser, IProductEntryMapper mapper,
    IProductBatchMerger merger, ILogger<CatalogScraper> logger) : ICatalogScraper
{
    private static readonly ImmutableList<CategoryEntry> Categories =
    [
        new("perfumes", null, "Ətirlər", "Perfumes"),
        new("hair-care", null, "Saça qulluq", "Hair Care"),
        new("makeup", null, "Makiyaj", "Makeup"),
        new("skincare", null, "Dəriyə qulluq", "Skincare")
    ];
    public async Task<ScrapeResult> FetchAsync(ImmutableList<Merchant> merchants, int maxPages, IReadOnlySet<string> existingReferences,
        CancellationToken cancellationToken)
    {
        var products = ImmutableList.CreateBuilder<ProductEntry>();
        var issues = ImmutableList.CreateBuilder<ScrapeIssue>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var listings = new Dictionary<string, MerchantListing>(StringComparer.Ordinal);
        var allListings = ImmutableList.CreateBuilder<MerchantListing>();
        var snapshots = ImmutableList.CreateBuilder<MerchantSnapshot>();
        var complete = true;
        var count = 0;
        var duplicates = 0;
        var existing = 0;
        foreach (var merchant in merchants)
        {
            var merchantSeen = new HashSet<string>(StringComparer.Ordinal);
            var observed = new HashSet<string>(StringComparer.Ordinal);
            var lastPage = 1;
            for (var page = 1; page <= Math.Min(lastPage, maxPages); page++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var url = page == 1 ? merchant.CatalogUrl : new UriBuilder(merchant.CatalogUrl) { Query = $"page={page}" }.Uri;
                var html = await client.GetAsync(url, cancellationToken);
                var parsed = parser.ParseCatalog(html, merchant);
                lastPage = Math.Max(lastPage, parsed.LastPage);
                if (parsed.Listings.Count == 0 || !parsed.Listings.Any(listing => !merchantSeen.Contains(listing.ProductId)))
                {
                    throw new InvalidDataException($"No new priced products found on {url}. Catalog markup or pagination may have changed; import stopped.");
                }
                logger.LogInformation("{Merchant}: page {Page}/{LastPage} ({Count} priced products)",
                    merchant.Name, page, Math.Min(lastPage, maxPages), parsed.Listings.Count);
                observed.UnionWith(parsed.ObservedProductIds);
                foreach (var listing in parsed.Listings)
                {
                    merchantSeen.Add(listing.ProductId);
                    observed.Add(listing.ProductId);
                    allListings.Add(listing);
                    count++;
                    if (!seen.Add(listing.ProductId))
                    {
                        duplicates++;
                        continue;
                    }
                    if (existingReferences.Contains($"birmarket:{listing.ProductId}"))
                    {
                        existing++;
                        continue;
                    }
                    // Merchants are passed in priority order: the first source wins.
                    listings.Add(listing.ProductId, listing);
                }
            }
            complete &= lastPage <= maxPages;
            if (merchant.Id is { } id) snapshots.Add(new MerchantSnapshot(id, [.. observed]));
        }

        foreach (var listing in listings.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var html = await client.GetAsync(listing.ProductUrl, cancellationToken);
                products.Add(mapper.Map(listing, parser.ParseProduct(html, listing.ProductUrl)));
            }
            catch (Exception exception) when (exception is InvalidDataException or HttpRequestException ||
                exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                issues.Add(new ScrapeIssue(listing.ProductUrl.AbsoluteUri, exception.Message));
            }
            if ((products.Count + issues.Count) % 25 == 0)
            {
                logger.LogInformation("Product details: {Processed}/{Total}", products.Count + issues.Count, listings.Count);
            }
        }
        var merged = merger.Merge(products.ToImmutable());
        var usedCategories = merged.SelectMany(product => product.CategoryKeys).ToHashSet(StringComparer.Ordinal);
        return new ScrapeResult(new CatalogFile([.. Categories.Where(category => usedCategories.Contains(category.Key))], merged),
            count, duplicates, existing, issues.ToImmutable(), [.. listings.Values])
        {
            AllListings = allListings.ToImmutable(), SourceEntries = products.ToImmutable(), Snapshots = snapshots.ToImmutable(), IsComplete = complete
        };
    }
}
