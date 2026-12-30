namespace BestSecret.Api.Features.Orders.Telegram;

internal sealed record TelegramSendResult(bool Sent, TimeSpan? RetryAfter, string? Error);
