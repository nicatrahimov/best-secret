namespace BestSecret.Api.Features.Orders.Telegram;

internal interface ITelegramRetryPolicy
{
    /// <param name="failedAttempts">Attempts that failed before this one.</param>
    TimeSpan Delay(int failedAttempts, TimeSpan? requested);
}
