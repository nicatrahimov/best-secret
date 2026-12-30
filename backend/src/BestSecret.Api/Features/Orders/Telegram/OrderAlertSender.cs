using BestSecret.Orders.Commands;
using BestSecret.Orders.Queries;

namespace BestSecret.Api.Features.Orders.Telegram;

internal sealed class OrderAlertSender(
    IGetDueOrderAlertsQuery getDue,
    IGetOrderQuery getOrder,
    IRecordOrderAlertCommand record,
    ITelegramOrderFormatter formatter,
    ITelegramClient telegram,
    ITelegramRetryPolicy retryPolicy,
    ILogger<OrderAlertSender> logger) : IOrderAlertSender
{
    public async Task SendDueAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var due = await getDue.QueryAsync();
            if (due.Count == 0) return;

            foreach (var alert in due)
            {
                if (await getOrder.QueryAsync(alert.OrderId) is not { } order) continue;

                var result = await telegram.SendAsync(formatter.Format(order), cancellationToken);
                if (result.Sent)
                {
                    await record.ExecuteAsync(alert, null);
                    logger.LogInformation("Order {Number} was sent to Telegram.", order.Number);
                    continue;
                }

                var delay = retryPolicy.Delay(alert.Attempts, result.RetryAfter);
                await record.ExecuteAsync(alert, delay);
                logger.LogWarning("Order {Number} was not sent to Telegram: {Error}. Next attempt in {Delay}.", order.Number, result.Error, delay);
                // The cause is almost always shared (network, token, limit), so leave the rest for the next round.
                return;
            }
        }
    }
}
