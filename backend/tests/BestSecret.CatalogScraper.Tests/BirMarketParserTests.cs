using BestSecret.Api.Features.Import.BirMarket;
namespace BestSecret.CatalogScraper.Tests;

public sealed class BirMarketParserTests
{
    private readonly BirMarketParser _parser = new();
    private readonly Merchant _merchant = new("Bestsecret", new Uri("https://birmarket.az/merchant/15647-bestsecret"));

    [Fact]
    public void Catalog_uses_only_merchant_product_links_and_preserves_discount_and_pagination()
    {
        var result = _parser.ParseCatalog("""
            <a href="/product/431385-khamrah"><img src="/photo.webp"><span>94.90 ₼</span><del>110.00 ₼</del> Khamrah 100 ml</a>
            <a href="/product/22-other"><span>34 ₼</span>Other</a>
            <a href="/product/22-other">Image only</a>
            <a href="https://example.org/product/99-other">1 ₼</a>
            <a href="/merchant/15647-bestsecret?page=61">61</a>
            <a href="/merchant/16289-trend?page=100">100</a>
            """, _merchant);

        Assert.Equal(61, result.LastPage);
        Assert.Equal(2, result.Listings.Count);
        Assert.Equal(new MerchantListing("431385", new Uri("https://birmarket.az/product/431385-khamrah"), 110m, 94.90m, "Bestsecret"), result.Listings[0]);
        Assert.Null(result.Listings[1].SalePrice);
    }

    [Fact]
    public void Product_uses_structured_metadata_without_using_other_seller_prices()
    {
        var details = _parser.ParseProduct("""
            <h1>Lattafa Khamrah 100 ml</h1>
            <script type="application/ld+json">{"@graph":[{"@type":"WebSite"},{"@type":"Product","name":"Other title","brand":{"name":"Lattafa"},"image":["https://strgimgr.umico.az/photo.webp",{"url":"https://strgimgr.umico.az/second.webp"}],"description":"Sweet fragrance","offers":{"price":59.99}}]}</script>
            <meta property="og:image" content="https://strgimgr.umico.az/photo.webp">
            """, new Uri("https://birmarket.az/product/431385-khamrah"));

        Assert.Equal("Lattafa Khamrah 100 ml", details.Name);
        Assert.Equal("Lattafa", details.Brand);
        Assert.Equal("Sweet fragrance", details.Description);
        Assert.Equal(2, details.Images.Count);
    }

    [Fact]
    public void Product_falls_back_to_visible_brand_and_open_graph_image()
    {
        var details = _parser.ParseProduct("""
            <h1>Product &amp; name</h1><div><span>Brend:</span><a>Alhambra</a></div>
            <meta content="https://strgimgr.umico.az/photo.webp" property="og:image">
            """, new Uri("https://birmarket.az/product/123-test"));
        Assert.Equal("Product & name", details.Name);
        Assert.Equal("Alhambra", details.Brand);
        Assert.Single(details.Images);
    }

    [Fact]
    public void Product_without_verified_metadata_is_rejected()
    {
        Assert.Throws<InvalidDataException>(() => _parser.ParseProduct("<h1>Unknown</h1>", new Uri("https://birmarket.az/product/123-test")));
    }

    [Fact]
    public void Parses_structured_audience_color_and_breadcrumb_category()
    {
        var details = _parser.ParseProduct("""
            <h1>Fixture</h1>
            <script type="application/ld+json">{"@type":"Product","brand":"Brand","image":"https://cdn.example.com/one.png","audience":{"suggestedGender":"female"},"color":"Red","additionalProperty":[{"name":"color code","value":"24"}]}</script>
            <script type="application/ld+json">{"@type":"BreadcrumbList","itemListElement":[{"name":"Makeup"},{"item":{"name":"Lipstick"}}]}</script>
            """, new Uri("https://birmarket.az/product/123-test"));
        Assert.Equal("Makeup Lipstick", details.Category);
        Assert.Equal("female", details.Audience);
        Assert.Equal("Red", details.Color);
        Assert.Equal("24", details.ColorCode);
    }

    [Fact]
    public void Conflicting_prices_within_the_same_merchant_are_rejected()
    {
        Assert.Throws<InvalidDataException>(() => _parser.ParseCatalog("""
            <a href="/product/123-test">10 ₼</a><a href="/product/123-test">12 ₼</a>
            """, _merchant));
    }
}
