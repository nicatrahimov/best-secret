using BestSecret.Products.Implementation.Mappers;
using BestSecret.Products.Implementation.Queries.Rows;
using BestSecret.Products.Models;
using BestSecret.Products.Queries;
using BestSecret.Sql.Queries;

namespace BestSecret.Products.Implementation.Queries;

internal sealed class GetAdminProductQuery(
    IBestSecretSingleOrDefaultQuery<AdminProductRow> productQuery,
    IBestSecretQuery<ProductVariantRow> variantsQuery,
    IBestSecretQuery<ProductImageModel> imagesQuery,
    IBestSecretQuery<Guid> categoryIdsQuery,
    IBestSecretQuery<Guid> audienceIdsQuery,
    IBestSecretQuery<ProductSourceLinkModel> sourceLinksQuery,
    IAdminProductMapper mapper) : IGetAdminProductQuery
{
    private const string ProductSql = """
        SELECT p.id AS "Id",
               p.brand AS "Brand",
               p.name_az AS "NameAz",
               p.name_en AS "NameEn",
               p.slug_az AS "SlugAz",
               p.slug_en AS "SlugEn",
               p.description_az AS "DescriptionAz",
               p.description_en AS "DescriptionEn",
               p.is_active AS "IsActive",
               p.is_featured AS "IsFeatured",
               p.is_best_seller AS "IsBestSeller",
               p.is_new AS "IsNew",
               p.sort_order AS "SortOrder",
               p.external_ref AS "ExternalRef",
               p.updated_at AS "UpdatedAt"
        FROM products p
        WHERE p.id = @id
        """;

    private const string VariantsSql = """
        SELECT v.id AS "Id",
               v.volume AS "Volume",
               v.color_az AS "ColorAz",
               v.color_en AS "ColorEn",
               v.color_code AS "ColorCode",
               v.color_hex AS "ColorHex",
               v.price AS "Price",
               v.sale_price AS "SalePrice",
               v.in_stock AS "InStock",
               v.is_default AS "IsDefault"
        FROM product_variants v
        WHERE v.product_id = @id
        ORDER BY v.sort_order, v.id
        """;

    private const string ImagesSql = """
        SELECT i.id AS "Id",
               i.file_key AS "FileKey",
               i.alt_az AS "AltAz",
               i.alt_en AS "AltEn",
               i.width AS "Width",
               i.height AS "Height"
        FROM product_images i
        WHERE i.product_id = @id
        ORDER BY i.sort_order, i.id
        """;

    private const string CategoryIdsSql = """
        SELECT pc.category_id
        FROM product_categories pc
        JOIN categories c ON c.id = pc.category_id
        WHERE pc.product_id = @id
        ORDER BY c.sort_order, c.id
        """;

    private const string AudienceIdsSql = """
        SELECT pa.audience_id
        FROM product_audiences pa
        JOIN audiences a ON a.id = pa.audience_id
        WHERE pa.product_id = @id
        ORDER BY a.sort_order, a.id
        """;

    // The import reference still leads to BirMarket after its store or variant was removed.
    private const string SourceLinksSql = """
        WITH links AS (
            SELECT l.product_url, string_agg(s.name, ', ' ORDER BY s.priority, s.name) AS stores,
                   NULLIF(concat_ws(', ', v.volume, v.color_az, v.color_code), '') AS variant,
                   bool_or(l.is_present) AS is_present, v.sort_order
            FROM birmarket_source_links l
            JOIN birmarket_stores s ON s.id = l.store_id
            JOIN product_variants v ON v.id = l.variant_id
            WHERE v.product_id = @id AND l.product_url IS NOT NULL
            GROUP BY l.product_url, v.id
            UNION ALL
            SELECT 'https://birmarket.az/product/' || substring(p.external_ref from '^birmarket:([0-9]+)$'), NULL, NULL, false, 0
            FROM products p
            WHERE p.id = @id AND p.external_ref ~ '^birmarket:[0-9]+$'
              AND NOT EXISTS (SELECT 1 FROM birmarket_source_links l JOIN product_variants v ON v.id = l.variant_id
                              WHERE v.product_id = p.id AND l.product_url IS NOT NULL)
        )
        SELECT l.product_url AS "Url", l.stores AS "Stores", l.variant AS "Variant", l.is_present AS "IsPresent"
        FROM links l
        ORDER BY l.sort_order, l.product_url
        """;

    public async Task<AdminProductModel?> QueryAsync(Guid id)
    {
        var parameters = new { id };
        var product = await productQuery.QueryAsync(ProductSql, parameters);
        if (product is null)
        {
            return null;
        }

        var variants = await variantsQuery.QueryAsync(VariantsSql, parameters);
        var images = await imagesQuery.QueryAsync(ImagesSql, parameters);
        var categoryIds = await categoryIdsQuery.QueryAsync(CategoryIdsSql, parameters);
        var audienceIds = await audienceIdsQuery.QueryAsync(AudienceIdsSql, parameters);

        var sourceLinks = await sourceLinksQuery.QueryAsync(SourceLinksSql, parameters);

        return mapper.ToModel(product, variants, images, categoryIds, audienceIds) with { SourceLinks = sourceLinks };
    }
}
