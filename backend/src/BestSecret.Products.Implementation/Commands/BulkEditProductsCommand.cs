using BestSecret.Products.Commands;
using BestSecret.Products.Exceptions;
using BestSecret.Products.Implementation.Commands.Rows;
using BestSecret.Products.Implementation.Validators;
using BestSecret.Products.Models;
using BestSecret.Sql.Transactions;

namespace BestSecret.Products.Implementation.Commands;

internal sealed class BulkEditProductsCommand(IBestSecretTransactionFactory transactions, IActiveProductRules activeRules,
    IProductSearchTextRebuilder searchText) : IBulkEditProductsCommand
{
    private const string ProductsSql = """
        SELECT p.id AS "Id", p.name_az AS "NameAz", p.name_en AS "NameEn", p.is_active AS "IsActive",
            (SELECT count(*) FROM product_categories c WHERE c.product_id = p.id)::int AS "CategoryCount",
            (SELECT count(*) FROM product_audiences a WHERE a.product_id = p.id)::int AS "AudienceCount",
            EXISTS (SELECT 1 FROM product_variants v WHERE v.product_id = p.id AND v.is_default) AS "HasDefaultVariant"
        FROM products p WHERE p.id = ANY(@ids)
        """;
    private const string CategoryExistsSql = "SELECT EXISTS (SELECT 1 FROM categories WHERE id = @id)";
    private const string AudienceExistsSql = "SELECT EXISTS (SELECT 1 FROM audiences WHERE id = @id)";
    private const string DeleteCategoriesSql = "DELETE FROM product_categories WHERE product_id = ANY(@ids)";
    private const string DeleteAudiencesSql = "DELETE FROM product_audiences WHERE product_id = ANY(@ids)";
    private const string AddCategorySql = """
        INSERT INTO product_categories (product_id, category_id)
        SELECT p.id, @categoryId FROM products p WHERE p.id = ANY(@ids) ON CONFLICT DO NOTHING
        """;
    private const string AddAudienceSql = """
        INSERT INTO product_audiences (product_id, audience_id)
        SELECT p.id, @audienceId FROM products p WHERE p.id = ANY(@ids) ON CONFLICT DO NOTHING
        """;
    private const string UpdateSql = """
        UPDATE products SET is_active = COALESCE(@isActive, is_active), updated_at = now() WHERE id = ANY(@ids)
        """;

    public async Task<int> ExecuteAsync(BulkEditProductsModel model)
    {
        if (model.ProductIds is null || model.ProductIds.Count is < 1 or > 100 || model.ProductIds.Contains(Guid.Empty))
            throw Invalid("productIds", "Select between 1 and 100 valid products.");
        if (model.IsActive is null && model.CategoryId is null && model.AudienceId is null)
            throw Invalid("change", "Select at least one change.");
        if (model.ReplaceCategories && model.CategoryId is null || model.ReplaceAudiences && model.AudienceId is null)
            throw Invalid("change", "Choose a replacement before replacing existing assignments.");

        var ids = model.ProductIds.Distinct().ToArray();
        await using var transaction = await transactions.BeginAsync();
        await transaction.LockCatalogAsync();
        var products = await transaction.QueryAsync<BulkEditProductRow>(ProductsSql, new { ids });
        if (products.Count != ids.Length)
            throw Invalid("productIds", "Some selected products no longer exist. Refresh the list and try again.");
        if (model.CategoryId is { } categoryId && !await transaction.QuerySingleOrDefaultAsync<bool>(CategoryExistsSql, new { id = categoryId }))
            throw Invalid("categoryId", "The selected category does not exist.");
        if (model.AudienceId is { } audienceId && !await transaction.QuerySingleOrDefaultAsync<bool>(AudienceExistsSql, new { id = audienceId }))
            throw Invalid("audienceId", "The selected audience does not exist.");

        var errors = new Dictionary<string, string[]>();
        foreach (var product in products.Where(p => model.IsActive ?? p.IsActive))
        {
            var violations = activeRules.Check(product.NameAz.Trim(), product.NameEn.Trim(),
                model.CategoryId.HasValue ? 1 : product.CategoryCount, model.AudienceId.HasValue ? 1 : product.AudienceCount);
            var messages = violations.Select(violation => violation.Message).ToList();
            if (!product.HasDefaultVariant) messages.Add("An active product needs a priced variant.");
            if (messages.Count > 0)
            {
                var label = string.IsNullOrWhiteSpace(product.NameAz) ? product.NameEn : product.NameAz;
                errors[product.Id.ToString()] = messages.Distinct().Select(message => $"{label} ({product.Id}): {message}").ToArray();
            }
        }
        if (errors.Count > 0) throw new ProductValidationException(errors);

        if (model.CategoryId.HasValue)
        {
            if (model.ReplaceCategories) await transaction.ExecuteAsync(DeleteCategoriesSql, new { ids });
            await transaction.ExecuteAsync(AddCategorySql, new { ids, categoryId = model.CategoryId.Value });
        }
        if (model.AudienceId.HasValue)
        {
            if (model.ReplaceAudiences) await transaction.ExecuteAsync(DeleteAudiencesSql, new { ids });
            await transaction.ExecuteAsync(AddAudienceSql, new { ids, audienceId = model.AudienceId.Value });
        }
        await transaction.ExecuteAsync(UpdateSql, new { ids, isActive = model.IsActive });
        if (model.CategoryId.HasValue) await searchText.ExecuteAsync(transaction, [.. ids]);
        await transaction.CommitAsync();
        return ids.Length;
    }

    private ProductValidationException Invalid(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
}
