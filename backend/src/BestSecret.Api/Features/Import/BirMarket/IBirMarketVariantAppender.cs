using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IBirMarketVariantAppender
{
    Task<Guid?> ExecuteAsync(Guid productId, VariantEntry variant, CancellationToken cancellationToken);
}
