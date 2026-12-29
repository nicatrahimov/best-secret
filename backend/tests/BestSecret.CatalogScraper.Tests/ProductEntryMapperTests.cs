using BestSecret.Api.Features.Import.BirMarket;
namespace BestSecret.CatalogScraper.Tests;

public sealed class ProductEntryMapperTests
{
    [Fact]
    public void Maps_merchant_price_and_known_metadata_but_never_invents_english_or_stock()
    {
        var mapper = new ProductEntryMapper();
        var listing = new MerchantListing("431385", new Uri("https://birmarket.az/product/431385-khamrah"), 110m, 94.90m, "Bestsecret");
        var details = new ProductDetails("Lattafa Khamrah uniseks ətir suyu 100 ml", "Lattafa", "Təsvir", ["https://example.com/photo.webp"]);
        var product = mapper.Map(listing, details);
        Assert.Equal("birmarket:431385", product.ExternalRef);
        Assert.Equal("Lattafa Khamrah uniseks ətir suyu", product.NameAz);
        Assert.Empty(product.NameEn);
        Assert.False(product.IsActive);
        Assert.Equal(new[] { "men", "women" }, product.AudienceCodes);
        Assert.Equal("perfumes", Assert.Single(product.CategoryKeys));
        var variant = Assert.Single(product.Variants);
        Assert.Equal("100 ml", variant.Volume);
        Assert.Equal(110m, variant.Price);
        Assert.Equal(94.90m, variant.SalePrice);
        Assert.False(variant.InStock);
    }
}
