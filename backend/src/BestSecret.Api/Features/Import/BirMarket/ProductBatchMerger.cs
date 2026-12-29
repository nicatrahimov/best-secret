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
                // Unknown volumes cannot be reliably distinguished from another listing of the same model.
                if (variant.Volume is not null && variants.All(old => old.Volume is not null && VariantKey(old) != VariantKey(variant)))
                {
                    variants.Add(variant with { IsDefault = false });
                }
            }
            result[index] = previous with
            {
                Variants = variants.ToImmutable(),
                ImageUrls = [.. previous.ImageUrls.Concat(product.ImageUrls).Distinct(StringComparer.Ordinal).Take(10)]
            };
            foreach (var key in keys) groups.TryAdd(key, index);
        }
        return result.ToImmutable();
    }

    private string VariantKey(VariantEntry variant) => string.Join('|', new[] { variant.Volume, variant.ColorCode, variant.ColorAz, variant.ColorEn }
        .Select(value => (value ?? string.Empty).Replace(" ", "", StringComparison.Ordinal).Replace("мл", "ml", StringComparison.OrdinalIgnoreCase).ToLowerInvariant()));
}
