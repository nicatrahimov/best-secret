namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IBirMarketParser
{
    MerchantPage ParseCatalog(string html, Merchant merchant);
    ProductDetails ParseProduct(string html, Uri productUrl);
}
