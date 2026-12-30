using BestSecret.Orders.Models;

namespace BestSecret.Api.Features.Orders.Telegram;

internal interface ITelegramOrderFormatter
{
    /// <summary>Azerbaijani text in Telegram HTML, within Telegram's message limit.</summary>
    string Format(OrderDetailModel order);
}
