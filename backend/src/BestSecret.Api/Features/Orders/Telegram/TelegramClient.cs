using System.Text.Json;
using BestSecret.Configuration;

namespace BestSecret.Api.Features.Orders.Telegram;

internal sealed class TelegramClient(HttpClient http, IBestSecretConfiguration configuration) : ITelegramClient
{
    public async Task<TelegramSendResult> SendAsync(string html, CancellationToken cancellationToken)
    {
        var telegram = configuration.Global.Telegram;
        try
        {
            using var response = await http.PostAsJsonAsync(
                $"https://api.telegram.org/bot{telegram.BotToken}/sendMessage",
                new { chat_id = telegram.ChatId, text = html, parse_mode = "HTML", link_preview_options = new { is_disabled = true } },
                cancellationToken);
            var body = await response.Content.ReadFromJsonAsync<TelegramResponse>(cancellationToken);
            if (response.IsSuccessStatusCode && body is { Ok: true }) return new TelegramSendResult(true, null, null);

            var retryAfter = body?.Parameters?.RetryAfter is { } seconds and > 0 ? TimeSpan.FromSeconds(seconds) : (TimeSpan?)null;

            return new TelegramSendResult(false, retryAfter, $"{(int)response.StatusCode} {body?.Description}");
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return new TelegramSendResult(false, null, exception.GetType().Name);
        }
    }
}
