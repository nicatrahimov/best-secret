using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;
using BestSecret.Products.Queries;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketVariantMapper(IImportCatalogQuery catalog, IImportProductIdentity identity,
    IGetAdminProductQuery products, IBirMarketVariantAppender appender, IBirMarketVariantIdentity variantIdentity) : IBirMarketVariantMapper
{
    public async Task<BirMarketMappingResult> ExecuteAsync(ImmutableList<ProductEntry> entries, Dictionary<string, Guid> known, CancellationToken cancellationToken)
    {
        var state = await catalog.QueryAsync();
        var imported = state.ExistingProducts.Where(row => row.ExternalRef?.StartsWith("birmarket:", StringComparison.Ordinal) == true).ToArray();
        var index = imported.SelectMany(row => identity.Keys(row.Brand, row.NameAz, row.NameEn).Select(key => (key, row)))
            .ToLookup(pair => pair.key, pair => pair.row, StringComparer.Ordinal);
        var issues = ImmutableList.CreateBuilder<string>();
        var mapped = new Dictionary<string, Guid>(known, StringComparer.Ordinal);
        var added = 0;
        var skipped = 0;
        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceId = entry.ExternalRef["birmarket:".Length..];
            if (mapped.ContainsKey(sourceId)) continue;
            var exact = imported.FirstOrDefault(row => row.ExternalRef == entry.ExternalRef);
            var matches = exact is null
                ? identity.Keys(entry.Brand, entry.NameAz, entry.NameEn).SelectMany(key => index[key]).DistinctBy(row => row.Id).ToArray()
                : [exact];
            if (matches.Length == 0)
            {
                // A manually created matching product was intentionally skipped by the importer.
                skipped++;
                continue;
            }
            if (matches.Length != 1 || entry.Variants.Count != 1)
            {
                issues.Add($"Ambiguous product or variant: {entry.ExternalRef}.");
                continue;
            }
            var product = await products.QueryAsync(matches[0].Id);
            if (product is null || product.ExternalRef?.StartsWith("birmarket:", StringComparison.Ordinal) != true)
            {
                issues.Add($"Product changed during sync: {entry.ExternalRef}.");
                continue;
            }
            var variant = entry.Variants[0];
            var key = variantIdentity.Key(variant.Volume, variant.ColorCode ?? variant.ColorAz);
            var matching = product.Variants.Where(item => variantIdentity.Key(item.Volume, item.ColorCode ?? item.ColorAz) == key).ToArray();
            if (matching.Length == 0 && (variant.Volume is not null || variant.ColorCode is not null || variant.ColorAz is not null) && product.Variants.Count < 50)
            {
                // Append just the new variant under the catalog lock; never rewrite admin-edited product fields.
                if (await appender.ExecuteAsync(product.Id, variant, cancellationToken) is { } newId)
                {
                    mapped[sourceId] = newId;
                    added++;
                    continue;
                }
                product = await products.QueryAsync(product.Id);
                matching = product?.Variants.Where(item => variantIdentity.Key(item.Volume, item.ColorCode ?? item.ColorAz) == key).ToArray() ?? [];
            }
            if (matching.Length != 1)
            {
                issues.Add($"Could not uniquely map variant: {entry.ExternalRef}.");
                continue;
            }
            mapped[sourceId] = matching[0].Id;
        }
        return new BirMarketMappingResult(mapped, added, skipped, issues.ToImmutable());
    }

}
