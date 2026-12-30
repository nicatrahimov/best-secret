using System.Collections.Immutable;
using System.Text.Json;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketImportFailures(IBestSecretQuery<BirMarketFailedImportRow> query, IBestSecretQuery<string> references,
    IBestSecretTransactionFactory transactions, ILogger<BirMarketImportFailures> logger) : IBirMarketImportFailures
{
    private const string QuerySql = """
        SELECT source_id AS "SourceId", product_url AS "ProductUrl", product_name AS "ProductName", merchant_name AS "MerchantName",
            stage AS "Stage", message AS "Message", http_status AS "HttpStatus", attempts AS "Attempts",
            first_failed_at AS "FirstFailedAt", last_failed_at AS "LastFailedAt", array_to_json(image_urls)::text AS "ImageUrlsJson"
        FROM birmarket_failed_imports ORDER BY last_failed_at DESC, source_id
        """;
    private const string RepairsSql = """
        SELECT p.external_ref FROM products p WHERE p.external_ref LIKE 'birmarket:%' AND (
            btrim(p.name_az) = '' OR btrim(p.name_en) = ''
            OR NOT EXISTS (SELECT 1 FROM product_categories c WHERE c.product_id = p.id)
            OR NOT EXISTS (SELECT 1 FROM product_audiences a WHERE a.product_id = p.id)
            OR NOT EXISTS (SELECT 1 FROM product_variants v WHERE v.product_id = p.id AND v.is_default)
            OR NOT EXISTS (SELECT 1 FROM product_images i WHERE i.product_id = p.id))
        """;
    private const string SaveSql = """
        INSERT INTO birmarket_failed_imports (source_id, product_url, product_name, merchant_name, stage, message, http_status, image_urls)
        VALUES (@sourceId, @productUrl, @productName, @merchantName, @stage, @message, @httpStatus, @imageUrls)
        ON CONFLICT (source_id) DO UPDATE SET product_url = EXCLUDED.product_url, product_name = EXCLUDED.product_name,
            merchant_name = EXCLUDED.merchant_name, stage = EXCLUDED.stage, message = EXCLUDED.message,
            http_status = EXCLUDED.http_status, attempts = birmarket_failed_imports.attempts + 1, last_failed_at = now(),
            image_urls = CASE WHEN cardinality(EXCLUDED.image_urls) = 0 AND EXCLUDED.stage <> 'image'
                              THEN birmarket_failed_imports.image_urls ELSE EXCLUDED.image_urls END
        """;
    private const string ResolvedSql = "DELETE FROM birmarket_failed_imports WHERE source_id = ANY(@ids)";

    public async Task<ImmutableList<BirMarketFailedImport>> QueryAsync()
    {
        var rows = await query.QueryAsync(QuerySql);
        return [.. rows.Select(row => new BirMarketFailedImport(row.SourceId, row.ProductUrl, row.ProductName, row.MerchantName,
            row.Stage, row.Message, row.HttpStatus, row.Attempts, row.FirstFailedAt, row.LastFailedAt,
            row.ImageUrlsJson is null ? [] : JsonSerializer.Deserialize<string[]>(row.ImageUrlsJson) ?? []))];
    }
    public Task<ImmutableList<string>> QueryRepairReferencesAsync() => references.QueryAsync(RepairsSql);

    public async Task SaveAsync(ImmutableList<BirMarketImportFailure> failures, ImmutableList<string> processedSources)
    {
        var grouped = failures.GroupBy(failure => failure.SourceId).ToArray();
        var failedIds = grouped.Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var resolved = processedSources.Distinct().Where(id => !failedIds.Contains(id)).ToArray();
        if (grouped.Length == 0 && resolved.Length == 0) return;
        await using var transaction = await transactions.BeginAsync();
        foreach (var group in grouped)
        {
            var failure = group.First();
            var message = string.Join(" | ", group.Select(item => item.Message).Distinct());
            var status = group.Select(item => item.HttpStatus).FirstOrDefault(value => value.HasValue);
            var imageUrls = group.SelectMany(item => item.ImageUrls).Distinct(StringComparer.Ordinal).ToArray();
            logger.LogWarning("Failed import {SourceId} {ProductUrl} ({Merchant}, {Stage}, HTTP {HttpStatus}): {Message}",
                failure.SourceId, failure.ProductUrl, failure.MerchantName, failure.Stage, status, message);
            await transaction.ExecuteAsync(SaveSql, new { failure.SourceId, failure.ProductUrl, failure.ProductName,
                failure.MerchantName, failure.Stage, message, httpStatus = status, imageUrls });
        }
        if (resolved.Length > 0) await transaction.ExecuteAsync(ResolvedSql, new { ids = resolved });
        await transaction.CommitAsync();
    }
}
