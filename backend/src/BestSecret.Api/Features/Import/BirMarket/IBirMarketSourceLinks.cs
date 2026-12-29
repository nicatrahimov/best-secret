using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IBirMarketSourceLinks
{
    Task<ImmutableList<BirMarketSourceLink>> QueryAsync();
    Task<BirMarketStockResult> ExecuteAsync(ImmutableList<MerchantSnapshot> snapshots, ImmutableList<MerchantListing> listings,
        IReadOnlyDictionary<string, Guid> mapped, bool allowAbsence, CancellationToken cancellationToken);
}
