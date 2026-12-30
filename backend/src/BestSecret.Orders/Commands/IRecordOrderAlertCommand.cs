using BestSecret.Orders.Models;

namespace BestSecret.Orders.Commands;

public interface IRecordOrderAlertCommand
{
    /// <param name="retryAfter">Null when the alert was sent; otherwise how long to wait before the next attempt.</param>
    Task ExecuteAsync(OrderAlertModel alert, TimeSpan? retryAfter);
}
