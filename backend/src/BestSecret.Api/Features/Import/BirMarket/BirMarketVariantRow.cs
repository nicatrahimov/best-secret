namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record BirMarketVariantRow(Guid Id, string? Volume, string? ColorCode, string? ColorAz = null);
