using System.Collections.Immutable;
using System.Text.RegularExpressions;
using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class ProductEntryMapper : IProductEntryMapper
{
    public ProductEntry Map(MerchantListing listing, ProductDetails details)
    {
        var volume = Regex.Match(details.Name, @"\b\d+(?:[.,]\d+)?\s*(?:ml|мл|qr|gr|g|q|г)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var productName = volume.Success ? details.Name.Remove(volume.Index, volume.Length).Trim(' ', ',', '-') : details.Name;
        if (productName.Length == 0) productName = details.Name;
        var description = details.Description is { Length: <= 5000 } ? details.Description : null;
        var categories = Categories(Normalize($"{details.Category} {details.Name}"));
        var audiences = Audiences(Normalize(details.Audience ?? string.Empty), Normalize($"{details.Category} {details.Name}"));
        return new ProductEntry($"birmarket:{listing.ProductId}", details.Brand, productName, productName, description, description,
            true, false, false, false, categories, audiences, details.Images,
            [new VariantEntry(volume.Success ? volume.Value : null, details.Color, details.Color, details.ColorCode, null,
                listing.Price, listing.SalePrice, true, true)]);
    }

    private ImmutableList<string> Audiences(string explicitAudience, string name)
    {
        var text = $"{explicitAudience} {name}";
        if (Contains(text, "uniseks", "unisex", "hamı üçün", "hər kəs üçün")) return ["men", "women"];
        if (Contains(text, "uşaq", "children", "kids", "baby", "körpə")) return ["kids"];
        var women = Contains(text, "qadın", "для женщин", "for women", "for her", "pour femme") ||
            explicitAudience is "female" or "women" or "woman" or "lady";
        var men = Contains(text, "kişi", "для мужчин", "for men", "for him", "pour homme") ||
            explicitAudience is "male" or "men" or "man";
        if (men && women) return ["men", "women"];
        if (men) return ["men"];
        if (women) return ["women"];
        return ["general"];
    }

    private ImmutableList<string> Categories(string text)
    {
        if (Contains(text, "şampun", "shampoo", "saç", "hair", "conditioner")) return ["hair-care"];
        if (Contains(text, "tonal krem", "dodaq boyası", "tuş", "makiyaj", "makeup", "make-up", "lipstick", "mascara", "foundation", "concealer", "pudra", "blush", "göz kölgəsi", "dırnaq lakı")) return ["makeup"];
        if (Contains(text, "üz", "serum", "skincare", "skin care", "sun cream", "sunscreen", "spf", "tonik", "toner", "micellar", "miselyar", "dəriyə qulluq")) return ["skincare"];
        if (Contains(text, "bədən", "body", "duş", "shower", "deodorant", "sabun", "soap", "antiperspirant")) return ["body-care"];
        if (Contains(text, "ətir", "parfum", "perfume", "cologne", "eau de toilette", "eau de parfum", "edp", "edt")) return ["perfumes"];
        return ["other"];
    }

    private bool Contains(string text, params string[] terms) => terms.Any(term => text.Contains(term, StringComparison.Ordinal));
    private string Normalize(string text) => text.Replace('İ', 'i').ToLowerInvariant();
}
