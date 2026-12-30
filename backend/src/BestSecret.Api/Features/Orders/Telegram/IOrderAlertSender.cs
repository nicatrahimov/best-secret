namespace BestSecret.Api.Features.Orders.Telegram;

internal interface IOrderAlertSender
{
    /// <summary>Sends every alert that is due and records the result.</summary>
    Task SendDueAsync(CancellationToken cancellationToken);
}
