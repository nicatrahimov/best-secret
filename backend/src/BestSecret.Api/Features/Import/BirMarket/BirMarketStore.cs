namespace BestSecret.Api.Features.Import.BirMarket;

public sealed record BirMarketStore(Guid Id, string Name, string CatalogUrl, bool IsEnabled, int Priority = 100);
