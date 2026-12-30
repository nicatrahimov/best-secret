using BestSecret.Api.Features.Orders.Telegram;

namespace BestSecret.Api.Tests.Orders;

public sealed class OrderAlertSignalTests
{
    private readonly OrderAlertSignal _signal = new();

    [Fact]
    public async Task A_notification_before_the_wait_is_not_lost()
    {
        _signal.Notify();
        _signal.Notify();

        var wait = _signal.WaitAsync(TimeSpan.FromMinutes(5), TestContext.Current.CancellationToken);

        await wait.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_wait_ends_by_itself() =>
        await _signal.WaitAsync(TimeSpan.FromMilliseconds(20), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Stopping_cancels_the_wait() => await Assert.ThrowsAnyAsync<OperationCanceledException>(
        () => _signal.WaitAsync(TimeSpan.FromMinutes(5), new CancellationToken(true)));
}
