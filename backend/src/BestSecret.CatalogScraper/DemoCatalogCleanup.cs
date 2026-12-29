using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;
using BestSecret.Sql.Transactions;
using BestSecret.Storage;

namespace BestSecret.CatalogScraper;

internal sealed class DemoCatalogCleanup(IBestSecretTransactionFactory transactions, IImageStore images) : IDemoCatalogCleanup
{
    private const string ProductsSql = """
        SELECT id AS "Id", external_ref AS "ExternalRef"
        FROM products WHERE external_ref = ANY(@references)
        """;
    private const string CategoriesSql = """
        SELECT id AS "Id", parent_id AS "ParentId", name_az AS "NameAz", name_en AS "NameEn", sort_order AS "SortOrder"
        FROM categories
        """;
    private const string LinksSql = """
        SELECT category_id AS "CategoryId", product_id AS "ProductId" FROM product_categories
        """;
    private const string DeleteProductSql = """
        DELETE FROM products WHERE id = @id AND external_ref = @reference
        """;
    private const string DeleteCategorySql = """
        DELETE FROM categories WHERE id = @id
          AND NOT EXISTS (SELECT 1 FROM product_categories WHERE category_id = @id)
          AND NOT EXISTS (SELECT 1 FROM categories WHERE parent_id = @id)
        """;

    public async Task<DemoCleanupReport> ExecuteAsync(ImmutableList<CategoryEntry> definitions, ImmutableList<string> references, bool dryRun, CancellationToken cancellationToken)
    {
        if (references.Count == 0) throw new InvalidDataException("No historical demo references configured.");
        ImmutableList<DemoProductRow> products;
        ImmutableList<DemoCategoryRow> categories;
        await using (var transaction = await transactions.BeginAsync())
        {
            await transaction.LockCatalogAsync();
            cancellationToken.ThrowIfCancellationRequested();
            products = await transaction.QueryAsync<DemoProductRow>(ProductsSql, new { references = references.ToArray() });
            var rows = await transaction.QueryAsync<DemoCategoryRow>(CategoriesSql);
            var links = await transaction.QueryAsync<DemoProductCategoryRow>(LinksSql);
            // Without any demo product references there is no evidence that an empty matching taxonomy is still demo data.
            categories = products.Count == 0 ? [] : SelectCategories(definitions, rows, links, products.Select(product => product.Id).ToHashSet());
            if (!dryRun)
            {
                foreach (var product in products)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (await transaction.ExecuteAsync(DeleteProductSql, new { id = product.Id, reference = product.ExternalRef }) != 1)
                        throw new InvalidOperationException($"Demo product {product.ExternalRef} changed during cleanup; rolling back.");
                }
                foreach (var category in categories)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (await transaction.ExecuteAsync(DeleteCategorySql, new { id = category.Id }) != 1)
                        throw new InvalidOperationException($"Category {category.NameEn} changed during cleanup; rolling back.");
                }
                await transaction.CommitAsync();
            }
        }

        var errors = ImmutableList.CreateBuilder<string>();
        if (!dryRun)
        {
            foreach (var key in products.Select(product => $"products/{product.Id}").Concat(categories.Select(category => $"categories/{category.Id}")))
            {
                try { await images.DeleteFolderAsync(key); }
                catch (Exception exception) { errors.Add($"{key}: {exception.Message}"); }
            }
        }
        return new DemoCleanupReport(dryRun, products, categories, errors.ToImmutable());
    }

    private ImmutableList<DemoCategoryRow> SelectCategories(ImmutableList<CategoryEntry> definitions, ImmutableList<DemoCategoryRow> rows,
        ImmutableList<DemoProductCategoryRow> links, HashSet<Guid> demoProducts)
    {
        var candidates = new Dictionary<string, DemoCategoryRow>(StringComparer.Ordinal);
        for (var index = 0; index < definitions.Count; index++)
        {
            var definition = definitions[index];
            if (definition.ParentKey is not null && !candidates.ContainsKey(definition.ParentKey)) continue;
            var parentId = definition.ParentKey is null ? (Guid?)null : candidates[definition.ParentKey].Id;
            var matches = rows.Where(row => row.NameAz == definition.NameAz && row.NameEn == definition.NameEn &&
                row.SortOrder == index + 1 && row.ParentId == parentId).ToArray();
            if (matches.Length == 1) candidates[definition.Key] = matches[0];
        }

        var selected = ImmutableList.CreateBuilder<DemoCategoryRow>();
        var selectedIds = new HashSet<Guid>();
        foreach (var candidate in candidates.Values.OrderByDescending(row => row.ParentId.HasValue))
        {
            if (links.Any(link => link.CategoryId == candidate.Id && !demoProducts.Contains(link.ProductId)) ||
                rows.Any(row => row.ParentId == candidate.Id && !selectedIds.Contains(row.Id))) continue;
            selected.Add(candidate);
            selectedIds.Add(candidate.Id);
        }
        return selected.ToImmutable();
    }
}
