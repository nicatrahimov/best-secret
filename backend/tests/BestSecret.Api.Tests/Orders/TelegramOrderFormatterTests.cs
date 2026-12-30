using System.Collections.Immutable;
using BestSecret.Api.Features.Orders.Telegram;
using BestSecret.Configuration;
using BestSecret.Configuration.Global;
using BestSecret.Orders.Models;
using NSubstitute;

namespace BestSecret.Api.Tests.Orders;

public sealed class TelegramOrderFormatterTests
{
    private readonly IBestSecretConfiguration _configuration = Substitute.For<IBestSecretConfiguration>();
    private readonly OrderLineModel _line = new(
        "Dior", "Sauvage", "Sauvage", "dior-sauvage", "dior-sauvage-en", "100 ml", "Qara", "Black", "N1", 100, 80, 20, 2, 160);
    private readonly OrderDetailModel _order;

    public TelegramOrderFormatterTests()
    {
        _configuration.Global.Returns(new GlobalConfiguration(
            new DatabaseConfiguration(""), new SiteConfiguration(new Uri("https://shop.test")), new ApiConfiguration(false),
            new JwtConfiguration(""), new AdminConfiguration("", "", 5), new StorageConfiguration("")));
        _order = new OrderDetailModel(
            Guid.Parse("01900000-0000-7000-8000-000000000001"), 1042, "new", "+994501234567", "en", "AZN", 200, 40, 160,
            DateTime.UtcNow, DateTime.UtcNow, null, false, [_line]);
    }

    [Fact]
    public void The_whole_order_is_shown() => Assert.Equal(
        """
        🛍 <b>Yeni sifariş №1042</b>
        📞 +994 50 123 45 67

        1. Dior Sauvage, 100 ml, Qara · N1
        2 × 80 AZN = 160 AZN (−20%)
        https://shop.test/mehsul/dior-sauvage

        <b>Cəmi: 160 AZN</b> (qənaət: 40 AZN)
        <a href="https://shop.test/admin/orders/01900000-0000-7000-8000-000000000001">Admin paneldə aç</a>
        """.ReplaceLineEndings("\n"), Format(_order));

    [Fact]
    public void A_simple_line_has_no_sum_discount_or_repeated_brand()
    {
        var line = _line with
        {
            NameAz = "Dior Homme", Volume = null, ColorAz = null, ColorCode = null, Price = 1234.5m, SalePrice = null, DiscountPercent = 0,
            Quantity = 1, LineTotal = 1234.5m
        };

        Assert.Contains("1. Dior Homme\n1 × 1.234,5 AZN\nhttps", Format(_order with { Lines = [line] }));
    }

    [Fact]
    public void A_missing_phone_says_that_whatsapp_confirmation_is_expected() =>
        Assert.Contains("📞 Nömrə yoxdur, WhatsApp təsdiqi gözlənilir\n", Format(_order with { Phone = null }));

    [Fact]
    public void A_foreign_phone_is_shown_as_it_is() => Assert.Contains("📞 +442079460958\n", Format(_order with { Phone = "+442079460958" }));

    [Fact]
    public void No_savings_are_mentioned_without_a_discount() => Assert.DoesNotContain("qənaət", Format(_order with { Savings = 0 }));

    [Fact]
    public void Html_in_names_is_escaped() =>
        Assert.Contains("Dolce &amp; Gabbana &lt;b&gt;Q&lt;/b&gt;", Format(_order with { Lines = [_line with { Brand = "Dolce & Gabbana", NameAz = "<b>Q</b>" }] }));

    [Fact]
    public void A_long_order_is_cut_but_keeps_its_total_and_link()
    {
        var text = Format(_order with { Lines = Enumerable.Repeat(_line, 100).ToImmutableList() });

        Assert.True(text.Length <= 4096);
        var shown = text.Split("https://shop.test/mehsul/").Length - 1;
        Assert.InRange(shown, 20, 99);
        Assert.Contains($"… və daha {100 - shown} məhsul\n\n<b>Cəmi: 160 AZN</b>", text);
        Assert.EndsWith("Admin paneldə aç</a>", text);
    }

    private string Format(OrderDetailModel order) => new TelegramOrderFormatter(_configuration).Format(order);
}
