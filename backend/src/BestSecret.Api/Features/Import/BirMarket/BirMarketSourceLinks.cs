using System.Collections.Immutable;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketSourceLinks(IBestSecretQuery<BirMarketSourceLink> query, IBestSecretTransactionFactory transactions)
    : IBirMarketSourceLinks
{
    private const string QuerySql = """
        SELECT store_id AS "StoreId", source_id AS "SourceId", variant_id AS "VariantId", is_present AS "IsPresent"
        FROM birmarket_source_links
        """;
    private const string StoresSql = """
        SELECT id AS "Id", name AS "Name", catalog_url AS "CatalogUrl", is_enabled AS "IsEnabled", priority AS "Priority"
        FROM birmarket_stores ORDER BY priority, created_at, merchant_key FOR UPDATE
        """;
    private const string UpsertSql = """
        INSERT INTO birmarket_source_links(store_id, source_id, variant_id, product_url, is_present, last_seen_at)
        SELECT @storeId, @sourceId, v.id, @productUrl, true, now()
        FROM product_variants v JOIN products p ON p.id = v.product_id
        WHERE v.id = @variantId AND p.external_ref LIKE 'birmarket:%'
        ON CONFLICT (store_id, source_id) DO UPDATE
          SET variant_id = EXCLUDED.variant_id, product_url = EXCLUDED.product_url, is_present = true, last_seen_at = now()
        """;
    private const string MissingSql = """
        UPDATE birmarket_source_links SET is_present = false
        WHERE store_id = @storeId AND is_present AND NOT (source_id = ANY(@observed))
        """;
    private const string StockSql = """
        WITH affected AS (
            SELECT DISTINCT variant_id FROM birmarket_source_links
            WHERE (store_id = ANY(@storeIds) AND @allowAbsence) OR variant_id = ANY(@confirmed)
        ), desired AS (
            SELECT a.variant_id, EXISTS (SELECT 1 FROM birmarket_source_links l WHERE l.variant_id = a.variant_id AND l.is_present) AS in_stock
            FROM affected a
        )
        UPDATE product_variants v SET in_stock = d.in_stock, updated_at = now()
        FROM desired d, products p
        WHERE v.id = d.variant_id AND p.id = v.product_id AND p.external_ref LIKE 'birmarket:%'
          AND v.in_stock IS DISTINCT FROM d.in_stock AND (d.in_stock OR @allowAbsence)
        RETURNING v.in_stock
        """;
    private const string LegacyMissingSql = """
        UPDATE product_variants v SET in_stock = false, updated_at = now()
        FROM products p WHERE v.product_id = p.id AND p.external_ref LIKE 'birmarket:%' AND v.in_stock
          AND NOT (p.external_ref = ANY(@observedRefs))
          AND NOT EXISTS (SELECT 1 FROM product_variants pv JOIN birmarket_source_links l ON l.variant_id = pv.id WHERE pv.product_id = p.id)
        """;
    private const string PriceSql = """
        WITH desired AS (
            SELECT id, price, CASE WHEN has_sale THEN sale ELSE NULL END AS sale_price
            FROM unnest(@ids, @prices, @sales, @hasSales) AS quote(id, price, sale, has_sale)
        )
        UPDATE product_variants v SET price = d.price, sale_price = d.sale_price, updated_at = now()
        FROM desired d, products p
        WHERE v.id = d.id AND v.product_id = p.id AND p.external_ref LIKE 'birmarket:%'
          AND (v.price IS DISTINCT FROM d.price OR v.sale_price IS DISTINCT FROM d.sale_price)
        """;

    public Task<ImmutableList<BirMarketSourceLink>> QueryAsync() => query.QueryAsync(QuerySql);

    public async Task<BirMarketStockResult> ExecuteAsync(ImmutableList<MerchantSnapshot> snapshots, ImmutableList<MerchantListing> listings,
        IReadOnlyDictionary<string, Guid> mapped, bool allowAbsence, CancellationToken cancellationToken)
    {
        await using var transaction = await transactions.BeginAsync();
        await transaction.LockCatalogAsync();
        var stores = await transaction.QueryAsync<BirMarketStore>(StoresSql);
        var enabled = stores.Where(store => store.IsEnabled).Select(store => store.Id).ToHashSet();
        var snapshotIds = snapshots.Select(snapshot => snapshot.StoreId).ToHashSet();
        var scanned = enabled.Intersect(snapshotIds).ToArray();
        allowAbsence &= enabled.SetEquals(snapshotIds) && scanned.Length > 0;
        var oldLinks = await transaction.QueryAsync<BirMarketSourceLink>(QuerySql);
        var confirmed = new HashSet<Guid>();
        var quotes = new Dictionary<Guid, MerchantListing>();
        var order = stores.Select((store, index) => (store.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index);
        // A large sudden catalog drop is more likely to be a broken/partial scrape; preserve stock until it is reviewed.
        foreach (var snapshot in snapshots)
        {
            var previous = oldLinks.Count(link => link.StoreId == snapshot.StoreId && link.IsPresent);
            if (previous >= 20 && snapshot.ObservedProductIds.Count * 2 < previous) allowAbsence = false;
        }
        foreach (var listing in listings.DistinctBy(listing => (listing.StoreId, listing.ProductId)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (listing.StoreId is not { } storeId || !scanned.Contains(storeId) || !mapped.TryGetValue(listing.ProductId, out var variantId)) continue;
            if (await transaction.ExecuteAsync(UpsertSql, new { storeId, sourceId = listing.ProductId, variantId, productUrl = listing.ProductUrl.AbsoluteUri }) != 1) allowAbsence = false;
            else
            {
                confirmed.Add(variantId);
                if (!quotes.TryGetValue(variantId, out var previous) || order[storeId] < order[previous.StoreId!.Value])
                    quotes[variantId] = listing;
            }
        }
        if (quotes.Count > 0)
            await transaction.ExecuteAsync(PriceSql, new
            {
                ids = quotes.Keys.ToArray(), prices = quotes.Values.Select(listing => listing.Price).ToArray(),
                sales = quotes.Values.Select(listing => listing.SalePrice ?? 0m).ToArray(),
                hasSales = quotes.Values.Select(listing => listing.SalePrice.HasValue).ToArray()
            });
        if (allowAbsence)
        {
            foreach (var snapshot in snapshots)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await transaction.ExecuteAsync(MissingSql, new { storeId = snapshot.StoreId, observed = snapshot.ObservedProductIds.ToArray() });
            }
        }
        var changes = await transaction.QueryAsync<bool>(StockSql, new { storeIds = scanned, confirmed = confirmed.ToArray(), allowAbsence });
        var unavailable = changes.Count(value => !value);
        if (allowAbsence && stores.All(store => store.IsEnabled))
        {
            var observedRefs = snapshots.SelectMany(snapshot => snapshot.ObservedProductIds).Distinct().Select(id => $"birmarket:{id}").ToArray();
            unavailable += await transaction.ExecuteAsync(LegacyMissingSql, new { observedRefs });
        }
        await transaction.CommitAsync();
        return new BirMarketStockResult(changes.Count(value => value), unavailable, allowAbsence);
    }
}
