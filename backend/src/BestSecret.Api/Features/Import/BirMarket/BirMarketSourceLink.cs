namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record BirMarketSourceLink(Guid StoreId, string SourceId, Guid VariantId, bool IsPresent);
