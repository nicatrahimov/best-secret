using System.Net;
using System.Text;
using System.Text.Json;
using BestSecret.Api.Features.Orders.Telegram;
using BestSecret.Api.Tests.Import;
using BestSecret.Configuration;
using BestSecret.Configuration.Global;
using NSubstitute;

namespace BestSecret.Api.Tests.Orders;

public sealed class TelegramClientTests
{
    private const string Token = "123:test-token";
    private readonly IBestSecretConfiguration _configuration = Substitute.For<IBestSecretConfiguration>();

    public TelegramClientTests() => _configuration.Global.Returns(new GlobalConfiguration(
        new DatabaseConfiguration(""), new SiteConfiguration(new Uri("https://shop.test")), new ApiConfiguration(false),
        new JwtConfiguration(""), new AdminConfiguration("", "", 5), new StorageConfiguration(""))
    {
        Telegram = new TelegramConfiguration(Token, "-100")
    });

    [Fact]
    public async Task The_text_goes_to_the_configured_chat()
    {
        Uri? address = null;
        var body = string.Empty;

        var result = await SendAsync(request =>
        {
            address = request.RequestUri;
            body = new StreamReader(request.Content!.ReadAsStream()).ReadToEnd();
            return Json(HttpStatusCode.OK, """{"ok":true,"result":{}}""");
        });

        Assert.Equal(new TelegramSendResult(true, null, null), result);
        Assert.Equal($"https://api.telegram.org/bot{Token}/sendMessage", address!.ToString());
        using var json = JsonDocument.Parse(body);
        Assert.Equal("-100", json.RootElement.GetProperty("chat_id").GetString());
        Assert.Equal("<b>text</b>", json.RootElement.GetProperty("text").GetString());
        Assert.Equal("HTML", json.RootElement.GetProperty("parse_mode").GetString());
        Assert.True(json.RootElement.GetProperty("link_preview_options").GetProperty("is_disabled").GetBoolean());
    }

    [Fact]
    public async Task A_limit_returns_how_long_to_wait() => Assert.Equal(
        new TelegramSendResult(false, TimeSpan.FromSeconds(42), "429 Too Many Requests"),
        await SendAsync(_ => Json(
            HttpStatusCode.TooManyRequests, """{"ok":false,"description":"Too Many Requests","parameters":{"retry_after":42}}""")));

    [Fact]
    public async Task A_refusal_returns_the_reason() => Assert.Equal(
        new TelegramSendResult(false, null, "400 Bad Request: chat not found"),
        await SendAsync(_ => Json(HttpStatusCode.BadRequest, """{"ok":false,"description":"Bad Request: chat not found"}""")));

    [Fact]
    public async Task Failures_never_contain_the_token()
    {
        var network = await SendAsync(_ => throw new HttpRequestException($"https://api.telegram.org/bot{Token}/ failed"));
        var html = await SendAsync(_ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>", Encoding.UTF8, "application/json") });
        var timeout = await SendAsync(_ => throw new TaskCanceledException());

        Assert.Equal(["HttpRequestException", "JsonException", "TaskCanceledException"], [network.Error, html.Error, timeout.Error]);
        Assert.DoesNotContain(Token, _configuration.Global.ToString());
    }

    private async Task<TelegramSendResult> SendAsync(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        using var http = new HttpClient(new ImportHttpHandler(respond));

        return await new TelegramClient(http, _configuration).SendAsync("<b>text</b>", TestContext.Current.CancellationToken);
    }

    private HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
