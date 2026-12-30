using System.Collections.Concurrent;
using BestSecret.Api.Features.Orders.Telegram;

namespace BestSecret.Api.IntegrationTests.Orders;

internal sealed class FakeTelegramClient : ITelegramClient
{
    public ConcurrentQueue<string> Messages { get; } = new();

    public bool Fails { get; set; }

    public Task<TelegramSendResult> SendAsync(string html, CancellationToken cancellationToken)
    {
        Messages.Enqueue(html);

        return Task.FromResult(Fails ? new TelegramSendResult(false, null, "test") : new TelegramSendResult(true, null, null));
    }
}
