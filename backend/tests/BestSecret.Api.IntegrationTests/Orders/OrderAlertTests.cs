using System.Net.Http.Json;
using BestSecret.Api.Features.Orders.Telegram;
using BestSecret.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BestSecret.Api.IntegrationTests.Orders;

public sealed class OrderAlertTests(BestSecretApiFactory factory) : IClassFixture<BestSecretApiFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;
    private readonly FakeTelegramClient _telegram = new();

    [Fact]
    public async Task An_order_is_announced_once_retried_after_a_failure_and_announced_again_with_a_phone()
    {
        var catalog = new TestCatalog(factory);
        var product = await catalog.ProductAsync("Dior", "Alert test", await catalog.CategoryAsync("Alerts"), price: 30);
        var variantId = await ScalarAsync<Guid>($"SELECT id FROM product_variants WHERE product_id = '{product}'");
        await using var host = WithTelegram();
        using var client = host.CreateClient();
        var key = Guid.CreateVersion7();

        _telegram.Fails = true;
        await OrderAsync(client, key, variantId, null);
        await UntilAsync("SELECT telegram_attempts = 1 AND telegram_next_attempt_at > now() + interval '20 seconds' FROM orders");
        Assert.Contains("Nömrə yoxdur", Assert.Single(_telegram.Messages));

        // The retry time comes: the next round sends it.
        _telegram.Fails = false;
        await ScalarAsync<object?>("UPDATE orders SET telegram_next_attempt_at = now()");
        host.Services.GetRequiredService<IOrderAlertSignal>().Notify();
        await UntilAsync("SELECT telegram_sent_at IS NOT NULL FROM orders");
        Assert.Equal(2, _telegram.Messages.Count);

        await OrderAsync(client, key, variantId, null);
        await OrderAsync(client, key, variantId, "0501234567");
        await UntilAsync("SELECT phone IS NOT NULL AND telegram_sent_at IS NOT NULL FROM orders");
        Assert.Equal(3, _telegram.Messages.Count);
        Assert.Contains("+994 50 123 45 67", _telegram.Messages.Last());
    }

    private WebApplicationFactory<Program> WithTelegram() => factory.WithWebHostBuilder(builder =>
    {
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            [new("TG:BOT:API:TOKEN", "test"), new("TG:CHAT:ID", "1")]));
        builder.ConfigureTestServices(services => services.AddSingleton<ITelegramClient>(_telegram));
    });

    private async Task OrderAsync(HttpClient client, Guid clientKey, Guid variantId, string? phone)
    {
        var response = await client.PostAsJsonAsync(
            "api/v1/orders",
            new { clientKey, lines = new[] { new { variantId, quantity = 1 } }, phone, language = "az", expectedTotal = 30 },
            _ct);
        response.EnsureSuccessStatusCode();
    }

    private async Task UntilAsync(string condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (await ScalarAsync<bool>(condition)) return;
            await Task.Delay(100, _ct);
        }

        Assert.Fail($"Not reached in 10 seconds: {condition}");
    }

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(_ct);
        await using var command = new NpgsqlCommand(sql, connection);

        return (T)(await command.ExecuteScalarAsync(_ct))!;
    }
}
