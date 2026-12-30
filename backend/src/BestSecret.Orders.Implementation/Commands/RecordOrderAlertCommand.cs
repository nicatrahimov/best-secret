using BestSecret.Orders.Commands;
using BestSecret.Orders.Models;
using BestSecret.Sql.Commands;

namespace BestSecret.Orders.Implementation.Commands;

internal sealed class RecordOrderAlertCommand(IBestSecretCommand command) : IRecordOrderAlertCommand
{
    // Matching alert_requested_at keeps an alert that was asked for again while this one was being sent.
    private const string SentSql = """
        UPDATE orders
        SET telegram_sent_at = now()
        WHERE id = @OrderId AND alert_requested_at = @RequestedAt
        """;

    private const string FailedSql = """
        UPDATE orders
        SET telegram_attempts = telegram_attempts + 1,
            telegram_next_attempt_at = now() + make_interval(secs => @Seconds)
        WHERE id = @OrderId AND alert_requested_at = @RequestedAt
        """;

    public Task ExecuteAsync(OrderAlertModel alert, TimeSpan? retryAfter) => retryAfter is { } delay
        ? command.ExecuteAsync(FailedSql, new { alert.OrderId, alert.RequestedAt, Seconds = delay.TotalSeconds })
        : command.ExecuteAsync(SentSql, new { alert.OrderId, alert.RequestedAt });
}
