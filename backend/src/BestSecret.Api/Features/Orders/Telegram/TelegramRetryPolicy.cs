namespace BestSecret.Api.Features.Orders.Telegram;

internal sealed class TelegramRetryPolicy : ITelegramRetryPolicy
{
    private const double FirstSeconds = 30;
    private const double MaxSeconds = 900;

    public TimeSpan Delay(int failedAttempts, TimeSpan? requested)
    {
        var delay = TimeSpan.FromSeconds(Math.Min(MaxSeconds, FirstSeconds * Math.Pow(2, Math.Max(0, failedAttempts))));

        return requested > delay ? requested.Value : delay;
    }
}
