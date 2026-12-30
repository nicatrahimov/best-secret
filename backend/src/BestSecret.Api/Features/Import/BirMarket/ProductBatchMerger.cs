using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;
using BestSecret.Api.Features.Import;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class ProductBatchMerger(IImportProductIdentity identity) : IProductBatchMerger
{
    public ImmutableList<ProductEntry> Merge(ImmutableList<ProductEntry> products)
    {
        var result = ImmutableList.CreateBuilder<ProductEntry>();
        var groups = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var product in products)
        {
            var keys = identity.Keys(product.Brand, product.NameAz, product.NameEn);
            var found = keys.FirstOrDefault(groups.ContainsKey);
            if (found is null)
            {
                foreach (var key in keys) groups.TryAdd(key, result.Count);
                result.Add(product);
                continue;
            }

            var index = groups[found];
            var previous = result[index];
            var variants = previous.Variants.ToBuilder();
            foreach (var variant in product.Variants)
            {
                // Unknown sizes/colors cannot be reliably distinguished from another listing of the same model.
                if (IsIdentified(variant) && variants.All(old => IsIdentified(old) && VariantKey(old) != VariantKey(variant)) && variants.Count < 50)
                {
                    variants.Add(variant with { IsDefault = false });
                }
            }
            result[index] = previous with
            {
                Variants = variants.ToImmutable(),
                CategoryKeys = previous.CategoryKeys.Contains("other") && !product.CategoryKeys.Contains("other") ? product.CategoryKeys : previous.CategoryKeys,
                AudienceCodes = previous.AudienceCodes.Contains("general") && !product.AudienceCodes.Contains("general") ? product.AudienceCodes : previous.AudienceCodes,
                ImageUrls = [.. previous.ImageUrls.Concat(product.ImageUrls).Distinct(StringComparer.Ordinal).Take(10)]
            };
            foreach (var key in keys) groups.TryAdd(key, index);
        }
        return result.ToImmutable();
    }

    private bool IsIdentified(VariantEntry variant) => variant.Volume is not null || variant.ColorCode is not null || variant.ColorAz is not null;

    private string VariantKey(VariantEntry variant) => string.Join('|', new[] { variant.Volume, variant.ColorCode ?? variant.ColorAz }
        .Select(value => (value ?? string.Empty).Replace(" ", "", StringComparison.Ordinal).Replace("мл", "ml", StringComparison.OrdinalIgnoreCase).ToLowerInvariant()));
}
