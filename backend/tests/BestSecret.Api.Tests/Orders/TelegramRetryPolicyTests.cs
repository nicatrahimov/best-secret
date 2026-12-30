using BestSecret.Api.Features.Orders.Telegram;

namespace BestSecret.Api.Tests.Orders;

public sealed class TelegramRetryPolicyTests
{
    [Theory]
    [InlineData(0, null, 30)]
    [InlineData(1, null, 60)]
    [InlineData(4, null, 480)]
    [InlineData(5, null, 900)]
    [InlineData(5000, null, 900)]
    [InlineData(0, 42, 42)]
    [InlineData(1, 5, 60)]
    [InlineData(0, 3600, 3600)]
    public void The_delay_doubles_to_a_limit_and_respects_telegram(int failed, int? requested, int expected) => Assert.Equal(
        TimeSpan.FromSeconds(expected),
        new TelegramRetryPolicy().Delay(failed, requested is { } seconds ? TimeSpan.FromSeconds(seconds) : null));
}
