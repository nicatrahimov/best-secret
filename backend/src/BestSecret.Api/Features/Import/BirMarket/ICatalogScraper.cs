using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

internal interface ICatalogScraper
{
    Task<ScrapeResult> FetchAsync(ImmutableList<Merchant> merchants, int maxPages, IReadOnlySet<string> existingReferences,
        CancellationToken cancellationToken);
    Task<ScrapeResult> FetchSelectedAsync(ImmutableList<Merchant> merchants, int maxPages, IReadOnlySet<string> sourceIds,
        CancellationToken cancellationToken);
}
