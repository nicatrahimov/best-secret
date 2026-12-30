using BestSecret.Orders.Models;
using BestSecret.Orders.Queries;
using BestSecret.Sql.Queries;

namespace BestSecret.Orders.Implementation.Queries;

internal sealed class GetOrderPageQuery(
    IBestSecretSingleOrDefaultQuery<int> countQuery,
    IBestSecretQuery<OrderListItemModel> itemsQuery) : IGetOrderPageQuery
{
    private const int MaxPageSize = 100;

    private const string FromSql = """
        FROM orders o
        WHERE (@status::text IS NULL OR o.status = @status)
          AND (@digits::text IS NULL OR o.number::text = @digits OR (@digits <> '' AND o.phone LIKE '%' || @digits || '%'))
        """;

    private const string ItemsSql = $"""
        SELECT o.id AS "Id",
               o.number AS "Number",
               o.status AS "Status",
               o.phone AS "Phone",
               (SELECT COALESCE(SUM(l.quantity), 0)::int FROM order_lines l WHERE l.order_id = o.id) AS "ItemCount",
               o.total AS "Total",
               o.currency_code AS "CurrencyCode",
               o.created_at AS "CreatedAt",
               (o.telegram_sent_at IS NULL AND o.telegram_attempts > 0) AS "AlertFailed"
        {FromSql}
        ORDER BY o.created_at DESC, o.number DESC
        LIMIT @limit OFFSET @offset
        """;

    public async Task<OrderPageModel> QueryAsync(OrderFilterModel filter)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);
        var status = filter.Status?.ToString().ToLowerInvariant();
        // "№1042", "050 123 45 67" and "+994 50 123" all search by their digits; phones are stored without the leading 0.
        var digits = string.IsNullOrWhiteSpace(filter.Search)
            ? null
            : string.Concat(filter.Search.Where(char.IsAsciiDigit)).TrimStart('0');

        var total = await countQuery.QueryAsync($"SELECT COUNT(*)::int {FromSql}", new { status, digits });
        var items = await itemsQuery.QueryAsync(ItemsSql, new { status, digits, limit = pageSize, offset = (long)(page - 1) * pageSize });

        return new OrderPageModel(items, page, pageSize, total);
    }
}
