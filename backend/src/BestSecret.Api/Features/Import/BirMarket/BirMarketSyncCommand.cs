using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketSyncCommand(IGetBirMarketStoresQuery stores, IBirMarketSourceLinks links, ICatalogScraper scraper,
    ICatalogImportCommand importer, IBirMarketVariantMapper mapper) : IBirMarketSyncCommand
{
    public async Task<BirMarketSyncResult> ExecuteAsync(CancellationToken cancellationToken)
    {
        var enabled = (await stores.QueryAsync()).Where(store => store.IsEnabled)
            .Select(store => new Merchant(store.Name, new Uri(store.CatalogUrl), store.Id)).ToImmutableList();
        if (enabled.Count == 0) throw new InvalidOperationException("Enable at least one BirMarket store before syncing.");
        var knownLinks = await links.QueryAsync();
        var known = knownLinks.GroupBy(link => link.SourceId, StringComparer.Ordinal)
            .Where(group => group.Select(link => link.VariantId).Distinct().Count() == 1)
            .ToDictionary(group => group.Key, group => group.First().VariantId, StringComparer.Ordinal);
        var existing = known.Keys.Select(id => $"birmarket:{id}").ToHashSet(StringComparer.Ordinal);
        // Listing failures abort before any catalog or availability mutation takes place.
        var scraped = await scraper.FetchAsync(enabled, 500, existing, cancellationToken);
        if (!scraped.IsComplete || scraped.Snapshots.Count != enabled.Count)
            throw new InvalidDataException("The complete active merchant catalog could not be verified. No changes were applied.");
        var currentIds = (await stores.QueryAsync()).Where(store => store.IsEnabled).Select(store => store.Id).ToHashSet();
        if (!currentIds.SetEquals(enabled.Select(merchant => merchant.Id!.Value)))
            throw new InvalidOperationException("Enabled stores changed during the catalog scan. Run sync again.");
        var report = await importer.ExecuteAsync(scraped.Catalog, cancellationToken);
        var mapping = await mapper.ExecuteAsync(scraped.SourceEntries, known, cancellationToken);
        var issues = scraped.Issues.Select(issue => $"{issue.Source}: {issue.Message}")
            .Concat(report.Items.Where(item => item.Status == "error").Select(item => $"{item.Key}: {string.Join(" ", item.Messages)}"))
            .Concat(mapping.Issues).ToImmutableList();
        var stock = await links.ExecuteAsync(scraped.Snapshots, scraped.AllListings, mapping.Mapped, issues.Count == 0, cancellationToken);
        if (!stock.AbsenceApplied)
            issues = issues.Add("Missing-product updates were withheld because the snapshot had errors, stores changed, or a large catalog drop was detected.");
        return new BirMarketSyncResult(enabled.Count, scraped.Listings, report.Created, mapping.AddedVariants,
            stock.Available, stock.Unavailable, report.Skipped, stock.AbsenceApplied, issues);
    }
}
