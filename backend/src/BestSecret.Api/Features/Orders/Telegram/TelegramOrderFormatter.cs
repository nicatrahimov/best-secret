using System.Globalization;
using BestSecret.Configuration;
using BestSecret.Orders.Models;

namespace BestSecret.Api.Features.Orders.Telegram;

internal sealed class TelegramOrderFormatter(IBestSecretConfiguration configuration) : ITelegramOrderFormatter
{
    private const int MaxLength = 4096;
    private const int CutNoteLength = 40;
    private const string AzerbaijanCode = "+994";

    private readonly NumberFormatInfo _numbers = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    public string Format(OrderDetailModel order)
    {
        var header = $"🛍 <b>Yeni sifariş №{order.Number}</b>\n"
            + (order.Phone is { } phone ? $"📞 {Phone(phone)}" : "📞 Nömrə yoxdur, WhatsApp təsdiqi gözlənilir");
        var savings = order.Savings > 0 ? $" (qənaət: {Money(order.Savings, order)})" : string.Empty;
        var admin = new Uri(configuration.Global.Site.BaseUrl, $"/admin/orders/{order.Id}");
        var footer = $"<b>Cəmi: {Money(order.Total, order)}</b>{savings}\n<a href=\"{admin}\">Admin paneldə aç</a>";

        var parts = new List<string> { header };
        var room = MaxLength - header.Length - footer.Length - CutNoteLength;
        for (var i = 0; i < order.Lines.Count; i++)
        {
            var entry = Line(order.Lines[i], i + 1, order);
            room -= entry.Length + 2;
            if (room < 0)
            {
                parts.Add($"… və daha {order.Lines.Count - i} məhsul");
                break;
            }

            parts.Add(entry);
        }

        parts.Add(footer);

        return string.Join("\n\n", parts);
    }

    private string Line(OrderLineModel line, int position, OrderDetailModel order)
    {
        var name = line.NameAz.StartsWith(line.Brand, StringComparison.OrdinalIgnoreCase) ? line.NameAz : $"{line.Brand} {line.NameAz}";
        var color = string.Join(" · ", new[] { line.ColorAz, line.ColorCode }.Where(text => !string.IsNullOrEmpty(text)));
        var details = string.Join(", ", new[] { name, line.Volume, color }.Where(text => !string.IsNullOrEmpty(text)));
        var sum = line.Quantity > 1 ? $" = {Money(line.LineTotal, order)}" : string.Empty;
        var discount = line.SalePrice is null ? string.Empty : $" (−{line.DiscountPercent}%)";
        var url = new Uri(configuration.Global.Site.BaseUrl, "/mehsul/" + Uri.EscapeDataString(line.SlugAz));

        return $"{position}. {Escape(details)}\n{line.Quantity} × {Money(line.SalePrice ?? line.Price, order)}{sum}{discount}\n{url}";
    }

    private string Money(decimal value, OrderDetailModel order) => $"{value.ToString("#,0.##", _numbers)} {Escape(order.CurrencyCode)}";

    private string Phone(string phone) => phone.StartsWith(AzerbaijanCode, StringComparison.Ordinal) && phone.Length == 13
        ? $"{AzerbaijanCode} {phone[4..6]} {phone[6..9]} {phone[9..11]} {phone[11..]}"
        : phone;

    private string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
