using System.Text.Json.Serialization;

namespace BestSecret.Api.Features.Orders.Telegram;

internal sealed record TelegramResponseParameters([property: JsonPropertyName("retry_after")] int? RetryAfter);
