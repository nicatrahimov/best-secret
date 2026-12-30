namespace BestSecret.Api.Features.Orders.Telegram;

internal interface ITelegramClient
{
    /// <summary>Sends HTML text to the configured chat. Failures are returned, and never contain the bot token.</summary>
    Task<TelegramSendResult> SendAsync(string html, CancellationToken cancellationToken);
}
