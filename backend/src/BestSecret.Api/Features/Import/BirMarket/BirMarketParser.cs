using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketParser : IBirMarketParser
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(3);

    public MerchantPage ParseCatalog(string html, Merchant merchant)
    {
        var listings = new Dictionary<string, MerchantListing>(StringComparer.Ordinal);
        var observed = new HashSet<string>(StringComparer.Ordinal);
        var lastPage = 1;
        foreach (Match anchor in Matches(html, "<a\\b(?<attributes>[^>]*)>(?<body>.*?)</a\\s*>"))
        {
            var href = Attribute(anchor.Groups["attributes"].Value, "href");
            if (!Uri.TryCreate(merchant.CatalogUrl, href, out var url) || !IsBirMarket(url))
            {
                continue;
            }
            if (url.AbsolutePath == merchant.CatalogUrl.AbsolutePath)
            {
                var page = Match(url.Query, @"(?:\?|&)page=(?<page>\d+)(?:&|$)");
                if (int.TryParse(page.Groups["page"].Value, out var pageNumber))
                {
                    lastPage = Math.Max(lastPage, pageNumber);
                }
            }

            var product = Match(url.AbsolutePath, @"^/product/(?<id>\d+)(?:-|/|$)");
            if (!product.Success)
            {
                continue;
            }
            var id = product.Groups["id"].Value;
            observed.Add(id);
            // Elements stay separated: the installment badge "0-0-12" before "200.00 ₼" must not become 12 200.00.
            var text = Text(Regex.Replace(anchor.Groups["body"].Value, "<[^>]+>", " | ", Options, RegexTimeout));
            var prices = Matches(text, @"(?<![\d.,-])(?<price>\d{1,3}(?: \d{3})+(?:[.,]\d{1,2})?|\d+(?:[.,]\d{1,2})?)[\s|]*(?:₼|AZN)")
                .Select(match => decimal.TryParse(match.Groups["price"].Value.Replace(" ", "", StringComparison.Ordinal).Replace(',', '.'),
                    NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price) ? price : 0m).ToArray();
            if (prices.Length is < 1 or > 2 || prices.Any(price => price <= 0 || price > 99_999_999.99m))
            {
                continue;
            }

            var regular = prices.Max();
            decimal? sale = prices.Min() < regular ? prices.Min() : null;
            var listing = new MerchantListing(id, new Uri(url.GetLeftPart(UriPartial.Path)), regular, sale, merchant.Name, merchant.Id);
            if (listings.TryGetValue(id, out var previous) && (previous.Price != regular || previous.SalePrice != sale))
            {
                throw new InvalidDataException($"Conflicting prices for product {id} on {merchant.Name}.");
            }
            listings[id] = listing;
        }

        return new MerchantPage([.. listings.Values], lastPage) { ObservedProductIds = [.. observed] };
    }

    public ProductDetails ParseProduct(string html, Uri productUrl)
    {
        var heading = Match(html, @"<h1\b[^>]*>(?<name>.*?)</h1\s*>");
        var name = Text(heading.Groups["name"].Value);
        string? brand = null;
        string? description = null;
        string? category = null;
        string? audience = null;
        string? color = null;
        string? colorCode = null;
        string? breadcrumb = null;
        var foundProduct = false;
        var images = ImmutableList.CreateBuilder<string>();

        foreach (Match script in Matches(html, @"<script\b(?<attributes>[^>]*)>(?<json>.*?)</script\s*>"))
        {
            if (!string.Equals(Attribute(script.Groups["attributes"].Value, "type"), "application/ld+json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            try
            {
                using var json = JsonDocument.Parse(script.Groups["json"].Value);
                breadcrumb ??= ReadBreadcrumb(json.RootElement);
                if (foundProduct) continue;
                var product = FindProduct(json.RootElement);
                if (product is not { } value)
                {
                    continue;
                }
                name = name.Length == 0 ? Text(String(value, "name") ?? string.Empty) : name;
                brand = String(value, "brand");
                if (value.TryGetProperty("brand", out var brandValue) && brandValue.ValueKind == JsonValueKind.Object)
                {
                    brand = String(brandValue, "name");
                }
                description = String(value, "description");
                category = String(value, "category");
                audience = String(value, "audience");
                color = String(value, "color");
                if (value.TryGetProperty("audience", out var audienceValue) && audienceValue.ValueKind == JsonValueKind.Object)
                    audience = String(audienceValue, "suggestedGender") ?? String(audienceValue, "audienceType");
                if (value.TryGetProperty("additionalProperty", out var properties) && properties.ValueKind == JsonValueKind.Array)
                    foreach (var property in properties.EnumerateArray())
                    {
                        var label = String(property, "name")?.Trim().ToLowerInvariant();
                        var text = String(property, "value");
                        if (label is "gender" or "cins" or "cinsiyyət" or "audience") audience ??= text;
                        if (label is "category" or "kateqoriya" or "məhsul növü") category ??= text;
                        if (label is "color" or "rəng") color ??= text;
                        if (label is "color code" or "rəng kodu" or "rəng nömrəsi") colorCode ??= text;
                    }
                if (value.TryGetProperty("image", out var image))
                {
                    ReadImages(image, productUrl, images);
                }
                foundProduct = true;
            }
            catch (JsonException)
            {
                // Other structured-data scripts may still contain the product.
            }
        }

        if (string.IsNullOrWhiteSpace(brand))
        {
            var label = Match(html, @"(?:Brend|Brand)\s*:\s*(?:<[^>]+>\s*){0,10}(?<brand>[^<]+)");
            brand = Text(label.Groups["brand"].Value);
        }
        // og:image is a 280 px copy of the first structured image, so it is only used when there is no other image.
        foreach (Match meta in images.Count > 0 ? [] : Matches(html, @"<meta\b(?<attributes>[^>]+)>").ToArray())
        {
            var attributes = meta.Groups["attributes"].Value;
            if (string.Equals(Attribute(attributes, "property"), "og:image", StringComparison.OrdinalIgnoreCase))
            {
                AddImage(Attribute(attributes, "content"), productUrl, images);
            }
        }

        if (name.Length is 0 or > 200 || string.IsNullOrWhiteSpace(brand) || brand.Length > 100 || images.Count == 0)
        {
            throw new InvalidDataException($"Product title, brand or image could not be verified: {productUrl}.");
        }
        return new ProductDetails(name, Text(brand), description is null ? null : Text(description), [.. images.Take(10)],
            category ?? breadcrumb, audience, color, colorCode);
    }

    private string? ReadBreadcrumb(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in value.EnumerateArray())
                if (ReadBreadcrumb(child) is { } result) return result;
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            if (String(value, "@type") == "BreadcrumbList" && value.TryGetProperty("itemListElement", out var items) &&
                items.ValueKind == JsonValueKind.Array)
            {
                var names = items.EnumerateArray().Select(item => String(item, "name") ??
                    (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("item", out var link) ? String(link, "name") : null))
                    .Where(name => !string.IsNullOrWhiteSpace(name));
                return string.Join(" ", names);
            }
            if (value.TryGetProperty("@graph", out var graph)) return ReadBreadcrumb(graph);
        }
        return null;
    }

    private JsonElement? FindProduct(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                var product = FindProduct(item);
                if (product is not null) return product;
            }
        }
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (String(value, "@type") == "Product" ||
                (value.TryGetProperty("@type", out var type) && type.ValueKind == JsonValueKind.Array &&
                 type.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.String && item.GetString() == "Product")))
            {
                return value;
            }
            if (value.TryGetProperty("@graph", out var graph)) return FindProduct(graph);
        }
        return null;
    }

    private void ReadImages(JsonElement value, Uri productUrl, ImmutableList<string>.Builder images)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray()) ReadImages(item, productUrl, images);
        }
        else if (value.ValueKind == JsonValueKind.String)
        {
            AddImage(value.GetString(), productUrl, images);
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            AddImage(String(value, "url") ?? String(value, "contentUrl"), productUrl, images);
        }
    }

    private void AddImage(string? value, Uri baseUrl, ImmutableList<string>.Builder images)
    {
        if (!string.IsNullOrWhiteSpace(value) && Uri.TryCreate(baseUrl, value, out var image) &&
            image.Scheme == Uri.UriSchemeHttps && image.UserInfo.Length == 0 && !images.Contains(image.AbsoluteUri))
        {
            images.Add(image.AbsoluteUri);
        }
    }

    private bool IsBirMarket(Uri url) => url.Scheme == Uri.UriSchemeHttps && url.Host == "birmarket.az" && url.IsDefaultPort && url.UserInfo.Length == 0;

    private string? String(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private string Text(string html) => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ", Options, RegexTimeout)), @"\s+", " ", Options, RegexTimeout).Trim();

    private string? Attribute(string html, string name)
    {
        var match = Match(html, $"(?:^|\\s){Regex.Escape(name)}\\s*=\\s*(?:\"(?<value>[^\"]*)\"|'(?<value>[^']*)'|(?<value>[^\\s>]+))");
        return match.Success ? WebUtility.HtmlDecode(match.Groups["value"].Value) : null;
    }

    private Match Match(string html, string pattern) => Regex.Match(html, pattern, Options, RegexTimeout);
    private MatchCollection Matches(string html, string pattern) => Regex.Matches(html, pattern, Options, RegexTimeout);
}
