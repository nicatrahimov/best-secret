namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record Merchant(string Name, Uri CatalogUrl, Guid? Id = null);
