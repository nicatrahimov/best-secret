using System.Collections.Immutable;
using System.Text.RegularExpressions;
using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class ProductEntryMapper : IProductEntryMapper
{
    public ProductEntry Map(MerchantListing listing, ProductDetails details)
    {
        var name = details.Name.ToLowerInvariant();
        var volume = Regex.Match(name, @"\b\d+(?:[.,]\d+)?\s*(?:ml|мл|qr|gr|g|q|г)\b", RegexOptions.CultureInvariant);
        ImmutableList<string> audiences = name.Contains("uniseks") || name.Contains("unisex") || name.Contains("hamı üçün")
            ? ["men", "women"] : name.Contains("kişilər üçün") || name.Contains("for men") ? ["men"]
            : name.Contains("qadınlar üçün") || name.Contains("for women") ? ["women"]
            : name.Contains("uşaqlar üçün") ? ["kids"] : [];
        ImmutableList<string> categories = name.Contains("ətir") || name.Contains("parfum") || name.Contains("perfume") ? ["perfumes"]
            : name.Contains("şampun") || name.Contains("saç") ? ["hair-care"]
            : name.Contains("tonal krem") || name.Contains("dodaq boyası") || name.Contains("tuş") || name.Contains("makiyaj") ? ["makeup"]
            : name.Contains("üz") || name.Contains("serum") ? ["skincare"] : [];
        var description = details.Description is { Length: <= 5000 } ? details.Description : null;
        var productName = volume.Success ? details.Name.Remove(volume.Index, volume.Length).Trim(' ', ',', '-') : details.Name;
        // The storefront requires both languages and reliable stock; merchant listings do not establish either.
        return new ProductEntry($"birmarket:{listing.ProductId}", details.Brand, productName, string.Empty, description, null,
            false, false, false, false, categories, audiences, details.Images,
            [new VariantEntry(volume.Success ? volume.Value : null, null, null, null, null, listing.Price, listing.SalePrice, false, true)]);
    }
}
