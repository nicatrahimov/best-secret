namespace BestSecret.Api.Features.Orders.Telegram;

/// <summary>Wakes the alert worker as soon as an order is saved.</summary>
public interface IOrderAlertSignal
{
    void Notify();

    /// <summary>Returns when notified, or after <paramref name="timeout"/>.</summary>
    Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken);
}
