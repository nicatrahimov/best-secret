using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketSyncCommand(IGetBirMarketStoresQuery stores, IBirMarketSourceLinks links, ICatalogScraper scraper,
    ICatalogImportCommand importer, IBirMarketVariantMapper mapper, IBirMarketImportFailures? failures = null,
    IBirMarketSyncProgress? progress = null, IProductBatchMerger? merger = null) : IBirMarketSyncCommand
{
    public Task<BirMarketSyncResult> ExecuteAsync(CancellationToken cancellationToken) => SyncAsync(false, cancellationToken);
    public Task<BirMarketSyncResult> RetryAsync(CancellationToken cancellationToken) => SyncAsync(true, cancellationToken);

    private async Task<BirMarketSyncResult> SyncAsync(bool retryOnly, CancellationToken cancellationToken)
    {
        progress?.Report("scan");
        var activeStores = (await stores.QueryAsync()).Where(store => store.IsEnabled).OrderBy(store => store.Priority).ToImmutableList();
        var enabled = activeStores.Select(store => new Merchant(store.Name, new Uri(store.CatalogUrl), store.Id)).ToImmutableList();
        if (enabled.Count == 0) throw new InvalidOperationException("Enable at least one BirMarket store before syncing.");
        var pending = failures is null ? [] : await failures.QueryAsync();
        var selected = pending.Select(item => item.SourceId).ToHashSet(StringComparer.Ordinal);
        if (retryOnly && selected.Count == 0)
            return new BirMarketSyncResult(enabled.Count, 0, 0, 0, 0, 0, 0, false, []) { RetryOnly = true };

        var repairRefs = failures is null ? [] : await failures.QueryRepairReferencesAsync();
        var repairSet = repairRefs.Concat(selected.Select(id => $"birmarket:{id}")).ToHashSet(StringComparer.Ordinal);
        var knownLinks = await links.QueryAsync();
        var known = knownLinks.GroupBy(link => link.SourceId, StringComparer.Ordinal)
            .Where(group => group.Select(link => link.VariantId).Distinct().Count() == 1)
            .ToDictionary(group => group.Key, group => group.First().VariantId, StringComparer.Ordinal);
        var existing = known.Keys.Select(id => $"birmarket:{id}").Where(reference => !repairSet.Contains(reference)).ToHashSet(StringComparer.Ordinal);
        // Listing failures abort before catalog or availability mutation. Retry scans listings for current prices but reads only failed details.
        var scraped = retryOnly
            ? await scraper.FetchSelectedAsync(enabled, 500, selected, cancellationToken)
            : await scraper.FetchAsync(enabled, 500, existing, cancellationToken);
        if (!scraped.IsComplete || scraped.Snapshots.Count != enabled.Count)
            throw new InvalidDataException("The complete active merchant catalog could not be verified. No changes were applied.");
        var current = (await stores.QueryAsync()).Where(store => store.IsEnabled).OrderBy(store => store.Priority).ToImmutableList();
        if (!current.SequenceEqual(activeStores))
            throw new InvalidOperationException("Enabled stores or priorities changed during the catalog scan. Run sync again.");

        progress?.Report("import");
        var catalog = scraped.Catalog;
        // Where a repair and a new duplicate have the same identity, keep the existing product's reference.
        if (merger is not null && scraped.SourceEntries.Any(entry => repairSet.Contains(entry.ExternalRef)))
            catalog = catalog with { Products = merger.Merge([.. scraped.SourceEntries.OrderByDescending(entry => repairSet.Contains(entry.ExternalRef))]) };
        var pendingImages = pending.Where(item => item.ImageUrls is { Length: > 0 })
            .ToDictionary(item => $"birmarket:{item.SourceId}", item => item.ImageUrls!, StringComparer.Ordinal);
        if (pendingImages.Count > 0)
            catalog = catalog with { Products = [.. catalog.Products.Select(entry => pendingImages.TryGetValue(entry.ExternalRef, out var urls)
                ? entry with { ImageUrls = [.. urls.Concat(entry.ImageUrls).Distinct(StringComparer.Ordinal).Take(10)] } : entry)] };
        var report = await importer.ExecuteAsync(catalog, cancellationToken);
        progress?.Report("mapping");
        var mapping = await mapper.ExecuteAsync(scraped.SourceEntries, known, cancellationToken);
        var issues = scraped.Issues.Select(issue => $"{issue.Source}: {issue.Message}")
            .Concat(report.Items.Where(item => item.Status == "error").Select(item => $"{item.Key}: {string.Join(" ", item.Messages)}"))
            .Concat(mapping.Issues).ToImmutableList();

        if (failures is not null)
        {
            var failed = CollectFailures(scraped, report, mapping, retryOnly, pending);
            var processed = scraped.SourceEntries.Select(entry => entry.ExternalRef["birmarket:".Length..]).Where(mapping.Mapped.ContainsKey)
                .Concat(report.Items.Where(item => item.Kind == "product" && item.Status != "error" && item.Key.StartsWith("birmarket:", StringComparison.Ordinal))
                    .Select(item => item.Key["birmarket:".Length..])).Distinct().ToImmutableList();
            await failures.SaveAsync(failed, processed);
        }

        progress?.Report("stock");
        var listings = retryOnly ? scraped.AllListings.Where(listing => selected.Contains(listing.ProductId)).ToImmutableList() : scraped.AllListings;
        // The listing scan is complete here, so a product that failed to import does not make other products' absence uncertain.
        // A listing that could not be matched does: it may belong to a variant that would be marked unavailable.
        var stock = await links.ExecuteAsync(scraped.Snapshots, listings, mapping.Mapped, !retryOnly && mapping.Issues.Count == 0, cancellationToken);
        issues = issues.AddRange(report.Items.Where(item => item.Status is "created" or "updated" && item.Messages.Count > 0)
            .Select(item => $"{item.Key}: {string.Join(" ", item.Messages)}"));
        if (!retryOnly && !stock.AbsenceApplied)
            issues = issues.Add("Missing-product updates were withheld because a listing could not be matched, stores changed, or a large catalog drop was detected.");
        var remaining = failures is null ? 0 : (await failures.QueryAsync()).Count;
        if (remaining > 0 && issues.Count == 0)
            issues = issues.Add($"{remaining} failed imports remain. See Failed imports for product links and retry options.");
        return new BirMarketSyncResult(enabled.Count, retryOnly ? listings.Count : scraped.Listings, report.Created, mapping.AddedVariants,
            stock.Available, stock.Unavailable, report.Skipped + (retryOnly ? 0 : scraped.ExistingReferences), stock.AbsenceApplied, issues)
        { FailedImports = remaining, RepairedProducts = report.Updated, RetryOnly = retryOnly };
    }

    private ImmutableList<BirMarketImportFailure> CollectFailures(ScrapeResult scraped, ImportReport report,
        BirMarketMappingResult mapping, bool retryOnly, ImmutableList<BirMarketFailedImport> pending)
    {
        var result = ImmutableList.CreateBuilder<BirMarketImportFailure>();
        var listingById = scraped.AllListings.Concat(scraped.SelectedListings).DistinctBy(listing => listing.ProductId)
            .ToDictionary(listing => listing.ProductId, StringComparer.Ordinal);
        var entryByRef = scraped.SourceEntries.DistinctBy(entry => entry.ExternalRef).ToDictionary(entry => entry.ExternalRef, StringComparer.Ordinal);
        foreach (var issue in scraped.Issues)
            if (issue.SourceId is { } id)
                result.Add(new BirMarketImportFailure(id, issue.Source, null, issue.MerchantName ?? "", "details", issue.Message, issue.HttpStatus));
        foreach (var item in report.Items.Where(item => item.Kind == "product" && (item.Status == "error" || item.FailureStage is not null)))
        {
            if (!item.Key.StartsWith("birmarket:", StringComparison.Ordinal)) continue;
            var id = item.Key["birmarket:".Length..];
            if (listingById.TryGetValue(id, out var listing))
                result.Add(new BirMarketImportFailure(id, listing.ProductUrl.AbsoluteUri, entryByRef.GetValueOrDefault(item.Key)?.NameAz,
                    listing.Merchant, item.FailureStage ?? "import", string.Join(" ", item.Messages), item.HttpStatus)
                { ImageUrls = item.FailedImageUrls });
        }
        foreach (var entry in scraped.SourceEntries)
        {
            var issue = mapping.Issues.FirstOrDefault(message => message.Contains(entry.ExternalRef + ".", StringComparison.Ordinal));
            var id = entry.ExternalRef["birmarket:".Length..];
            if (issue is not null && listingById.TryGetValue(id, out var listing))
                result.Add(new BirMarketImportFailure(id, listing.ProductUrl.AbsoluteUri, entry.NameAz, listing.Merchant, "mapping", issue, null));
        }
        if (retryOnly)
            foreach (var item in pending.Where(item => !listingById.ContainsKey(item.SourceId)))
                result.Add(new BirMarketImportFailure(item.SourceId, item.ProductUrl, item.ProductName, item.MerchantName,
                    "listing", "Product is not currently listed with a valid price in an enabled store.", null));
        return result.ToImmutable();
    }
}
