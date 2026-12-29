using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IBirMarketVariantMapper
{
    Task<BirMarketMappingResult> ExecuteAsync(ImmutableList<ProductEntry> entries, Dictionary<string, Guid> known, CancellationToken cancellationToken);
}
