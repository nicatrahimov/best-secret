using BestSecret.Api.Features.Import.BirMarket;
namespace BestSecret.CatalogScraper.Tests;

public sealed class ProductEntryMapperTests
{
    [Fact]
    public void Maps_merchant_price_and_publishes_with_original_name_in_both_languages()
    {
        var mapper = new ProductEntryMapper();
        var listing = new MerchantListing("431385", new Uri("https://birmarket.az/product/431385-khamrah"), 110m, 94.90m, "Bestsecret");
        var details = new ProductDetails("Lattafa Khamrah uniseks ətir suyu 100 ml", "Lattafa", "Təsvir", ["https://example.com/photo.webp"]);
        var product = mapper.Map(listing, details);
        Assert.Equal("birmarket:431385", product.ExternalRef);
        Assert.Equal("Lattafa Khamrah uniseks ətir suyu", product.NameAz);
        Assert.Equal(product.NameAz, product.NameEn);
        Assert.True(product.IsActive);
        Assert.Equal(new[] { "men", "women" }, product.AudienceCodes);
        Assert.Equal("perfumes", Assert.Single(product.CategoryKeys));
        var variant = Assert.Single(product.Variants);
        Assert.Equal("100 ml", variant.Volume);
        Assert.Equal(110m, variant.Price);
        Assert.Equal(94.90m, variant.SalePrice);
        Assert.True(variant.InStock);
    }

    [Fact]
    public void Unknown_metadata_uses_neutral_audience_and_other_category()
    {
        var listing = new MerchantListing("1", new Uri("https://birmarket.az/product/1-fixture"), 25m, null, "Store");
        var product = new ProductEntryMapper().Map(listing, new ProductDetails("Fixture", "Brand", null, ["https://example.com/image.webp"]));
        Assert.Equal(["general"], product.AudienceCodes);
        Assert.Equal(["other"], product.CategoryKeys);
        Assert.Equal("Fixture", product.NameEn);
        Assert.True(product.IsActive);
    }

    [Fact]
    public void Structured_metadata_provides_category_audience_and_color()
    {
        var listing = new MerchantListing("1", new Uri("https://birmarket.az/product/1-fixture"), 25m, null, "Store");
        var product = new ProductEntryMapper().Map(listing, new ProductDetails("Fixture", "Brand", null,
            ["https://example.com/image.webp"], "Makeup", "female", "Red", "24"));
        Assert.Equal(["women"], product.AudienceCodes);
        Assert.Equal(["makeup"], product.CategoryKeys);
        Assert.Equal("24", Assert.Single(product.Variants).ColorCode);
    }
}
