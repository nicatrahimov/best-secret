using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IProductEntryMapper
{
    ProductEntry Map(MerchantListing listing, ProductDetails details);
}
