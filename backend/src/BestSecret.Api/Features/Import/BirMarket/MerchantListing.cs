namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record MerchantListing(string ProductId, Uri ProductUrl, decimal Price, decimal? SalePrice, string Merchant, Guid? StoreId = null);
