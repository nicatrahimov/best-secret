using System.Text.Json.Serialization;

namespace BestSecret.Api.Features.Orders.Telegram;

internal sealed record TelegramResponse(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("parameters")] TelegramResponseParameters? Parameters);
