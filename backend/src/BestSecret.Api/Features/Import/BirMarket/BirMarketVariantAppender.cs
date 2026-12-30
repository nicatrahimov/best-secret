using BestSecret.Api.Features.Import.Entries;
using BestSecret.Products.Commands;
using BestSecret.Sql.Transactions;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketVariantAppender(IBestSecretTransactionFactory transactions, IBirMarketVariantIdentity identity,
    IRebuildProductsSearchTextCommand rebuildSearchText) : IBirMarketVariantAppender
{
    private const string ImportedSql = "SELECT EXISTS (SELECT 1 FROM products WHERE id = @productId AND external_ref LIKE 'birmarket:%')";
    private const string VariantsSql = """
        SELECT id AS "Id", volume AS "Volume", color_code AS "ColorCode", color_az AS "ColorAz" FROM product_variants WHERE product_id = @productId
        """;
    private const string InsertSql = """
        INSERT INTO product_variants (id, product_id, sort_order, volume, color_az, color_en, color_code, color_hex, price, sale_price, in_stock, is_default)
        VALUES (@id, @productId, (SELECT COALESCE(MAX(sort_order)+1, 0) FROM product_variants WHERE product_id = @productId),
            @volume, @colorAz, @colorEn, @colorCode, @colorHex, @price, @salePrice, false,
            NOT EXISTS (SELECT 1 FROM product_variants WHERE product_id = @productId))
        """;
    private const string TouchSql = "UPDATE products SET updated_at = now() WHERE id = @productId";

    public async Task<Guid?> ExecuteAsync(Guid productId, VariantEntry variant, CancellationToken cancellationToken)
    {
        if ((variant.Volume is null && variant.ColorCode is null && variant.ColorAz is null) || variant.Price is <= 0 or > 99_999_999.99m || decimal.Round(variant.Price, 2) != variant.Price ||
            (variant.SalePrice is { } sale && (sale < 0 || sale >= variant.Price || decimal.Round(sale, 2) != sale))) return null;
        Guid id;
        await using (var transaction = await transactions.BeginAsync())
        {
            await transaction.LockCatalogAsync();
            cancellationToken.ThrowIfCancellationRequested();
            if (!await transaction.QuerySingleOrDefaultAsync<bool>(ImportedSql, new { productId })) return null;
            var existing = await transaction.QueryAsync<BirMarketVariantRow>(VariantsSql, new { productId });
            var key = identity.Key(variant.Volume, variant.ColorCode ?? variant.ColorAz);
            if (existing.Any(row => identity.Key(row.Volume, row.ColorCode ?? row.ColorAz) == key) || existing.Count >= 50) return null;
            id = Guid.CreateVersion7();
            await transaction.ExecuteAsync(InsertSql, new { id, productId, variant.Volume, variant.ColorAz, variant.ColorEn,
                variant.ColorCode, variant.ColorHex, variant.Price, variant.SalePrice });
            await transaction.ExecuteAsync(TouchSql, new { productId });
            await transaction.CommitAsync();
        }
        await rebuildSearchText.ExecuteAsync([productId]);
        return id;
    }
}
