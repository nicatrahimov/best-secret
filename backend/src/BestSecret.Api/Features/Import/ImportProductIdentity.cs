using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BestSecret.Api.Features.Import;

internal sealed class ImportProductIdentity : IImportProductIdentity
{
    public ImmutableList<string> Keys(string brand, string nameAz, string nameEn)
    {
        var canonicalBrand = Normalize(brand);
        canonicalBrand = canonicalBrand switch
        {
            "lattafa perfumes" => "lattafa",
            "maison alhambra" => "alhambra",
            _ => canonicalBrand
        };
        if (canonicalBrand.Length == 0)
        {
            return [];
        }

        return [.. new[] { nameAz, nameEn }.Select(name => ModelName(name, canonicalBrand))
            .Where(name => name.Length > 0).Select(name => $"{canonicalBrand}|{name}").Distinct(StringComparer.Ordinal)];
    }

    private string ModelName(string name, string brand)
    {
        var value = Normalize(name);
        value = Regex.Replace(value, @"\b(\d+(?:[.,]\d+)?)\s*(ml|мл|gr|qr|g|q|г)\b", " ", RegexOptions.CultureInvariant);
        value = Regex.Replace(value, @"\b(lattafa perfumes|maison alhambra)\b", match =>
            match.Value == "lattafa perfumes" ? "lattafa" : "alhambra", RegexOptions.CultureInvariant);
        value = Regex.Replace(value, $@"\b{Regex.Escape(brand)}\b", " ", RegexOptions.CultureInvariant);
        value = Regex.Replace(value, @"\b(kisiler ucun|qadinlar ucun|hami ucun|for men|for women|unisex|uniseks|etir suyu|eau de parfum|eau de toilette|edp|edt|etir|perfume)\b", match =>
            match.Value is "eau de toilette" or "edt" ? " edt " : " ", RegexOptions.CultureInvariant);
        return Regex.Replace(value, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
    }

    private string Normalize(string input)
    {
        var result = new StringBuilder();
        foreach (var character in (input ?? string.Empty).ToLowerInvariant().Replace('ə', 'e').Replace('ı', 'i').Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }
            result.Append(char.IsLetterOrDigit(character) ? character : ' ');
        }
        return Regex.Replace(result.ToString(), @"\s+", " ", RegexOptions.CultureInvariant).Trim();
    }
}
