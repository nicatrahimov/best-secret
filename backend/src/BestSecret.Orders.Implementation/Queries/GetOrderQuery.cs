using BestSecret.Orders.Implementation.Queries.Rows;
using BestSecret.Orders.Models;
using BestSecret.Orders.Queries;
using BestSecret.Sql.Queries;

namespace BestSecret.Orders.Implementation.Queries;

internal sealed class GetOrderQuery(
    IBestSecretSingleOrDefaultQuery<OrderRow> orderQuery,
    IBestSecretQuery<OrderLineModel> linesQuery) : IGetOrderQuery
{
    private const string OrderSql = """
        SELECT o.id AS "Id",
               o.number AS "Number",
               o.status AS "Status",
               o.phone AS "Phone",
               o.language AS "Language",
               o.currency_code AS "CurrencyCode",
               o.subtotal AS "Subtotal",
               o.savings AS "Savings",
               o.total AS "Total",
               o.created_at AS "CreatedAt",
               o.status_changed_at AS "StatusChangedAt",
               o.telegram_sent_at AS "TelegramSentAt",
               (o.telegram_sent_at IS NULL AND o.telegram_attempts > 0) AS "AlertFailed"
        FROM orders o
        WHERE o.id = @orderId
        """;

    private const string LinesSql = """
        SELECT l.brand AS "Brand",
               l.name_az AS "NameAz",
               l.name_en AS "NameEn",
               l.slug_az AS "SlugAz",
               l.slug_en AS "SlugEn",
               l.volume AS "Volume",
               l.color_az AS "ColorAz",
               l.color_en AS "ColorEn",
               l.color_code AS "ColorCode",
               l.price AS "Price",
               l.sale_price AS "SalePrice",
               l.discount_percent AS "DiscountPercent",
               l.quantity AS "Quantity",
               l.line_total AS "LineTotal"
        FROM order_lines l
        WHERE l.order_id = @orderId
        ORDER BY l.position
        """;

    public async Task<OrderDetailModel?> QueryAsync(Guid orderId)
    {
        var order = await orderQuery.QueryAsync(OrderSql, new { orderId });
        if (order is null) return null;

        var lines = await linesQuery.QueryAsync(LinesSql, new { orderId });

        return new OrderDetailModel(
            order.Id, order.Number, order.Status, order.Phone, order.Language, order.CurrencyCode, order.Subtotal, order.Savings,
            order.Total, order.CreatedAt, order.StatusChangedAt, order.TelegramSentAt, order.AlertFailed, lines);
    }
}
