using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Api.Features.Import.Entries;
using BestSecret.Api.Features.Import;

namespace BestSecret.CatalogScraper.Tests;

public sealed class ProductBatchMergerTests
{
    [Fact]
    public void Same_model_groups_known_sizes_and_keeps_first_merchants_price_for_each_size()
    {
        var mapper = new ProductEntryMapper();
        var first = Product(mapper, "1", "Lattafa Khamrah 100 ml", 90m);
        var duplicate = Product(mapper, "2", "Lattafa Khamrah 100ml", 75m);
        var differentSize = Product(mapper, "3", "Lattafa Khamrah 50 ml", 50m);
        var differentModel = Product(mapper, "4", "Lattafa Khamrah Qahwa 100 ml", 95m);
        var result = new ProductBatchMerger(new ImportProductIdentity()).Merge([first, duplicate, differentSize, differentModel]);

        Assert.Equal(2, result.Count);
        Assert.Equal("birmarket:1", result[0].ExternalRef);
        Assert.Equal(2, result[0].Variants.Count);
        Assert.Equal(90m, result[0].Variants[0].Price);
        Assert.Equal(50m, result[0].Variants[1].Price);
        Assert.Single(result[0].Variants, variant => variant.IsDefault);
    }

    private ProductEntry Product(ProductEntryMapper mapper, string id, string name, decimal price) =>
        mapper.Map(new MerchantListing(id, new Uri($"https://birmarket.az/product/{id}-test"), price, null, "Bestsecret"),
            new ProductDetails(name, "Lattafa", null, []));
}
