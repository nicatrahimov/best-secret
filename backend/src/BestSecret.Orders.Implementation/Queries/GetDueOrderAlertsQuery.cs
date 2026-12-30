using System.Collections.Immutable;
using BestSecret.Orders.Models;
using BestSecret.Orders.Queries;
using BestSecret.Sql.Queries;

namespace BestSecret.Orders.Implementation.Queries;

internal sealed class GetDueOrderAlertsQuery(IBestSecretQuery<OrderAlertModel> query) : IGetDueOrderAlertsQuery
{
    private const string Sql = """
        SELECT o.id AS "OrderId", o.alert_requested_at AS "RequestedAt", o.telegram_attempts AS "Attempts"
        FROM orders o
        WHERE o.telegram_sent_at IS NULL
          AND o.telegram_next_attempt_at <= now()
          AND o.alert_requested_at > now() - interval '24 hours'
        ORDER BY o.number
        LIMIT 20
        """;

    public Task<ImmutableList<OrderAlertModel>> QueryAsync() => query.QueryAsync(Sql);
}
