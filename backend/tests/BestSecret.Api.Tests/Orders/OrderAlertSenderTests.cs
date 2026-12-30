using System.Collections.Immutable;
using BestSecret.Api.Features.Orders.Telegram;
using BestSecret.Orders.Commands;
using BestSecret.Orders.Models;
using BestSecret.Orders.Queries;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BestSecret.Api.Tests.Orders;

public sealed class OrderAlertSenderTests
{
    private readonly IGetDueOrderAlertsQuery _due = Substitute.For<IGetDueOrderAlertsQuery>();
    private readonly IGetOrderQuery _orders = Substitute.For<IGetOrderQuery>();
    private readonly IRecordOrderAlertCommand _record = Substitute.For<IRecordOrderAlertCommand>();
    private readonly ITelegramOrderFormatter _formatter = Substitute.For<ITelegramOrderFormatter>();
    private readonly ITelegramClient _telegram = Substitute.For<ITelegramClient>();
    private readonly OrderAlertModel _first = new(Guid.CreateVersion7(), DateTime.UtcNow, 0);
    private readonly OrderAlertModel _second = new(Guid.CreateVersion7(), DateTime.UtcNow, 2);

    public OrderAlertSenderTests()
    {
        _orders.QueryAsync(Arg.Any<Guid>()).Returns(call => new OrderDetailModel(
            call.Arg<Guid>(), 1001, "new", null, "az", "AZN", 1, 0, 1, default, default, null, false, []));
        _formatter.Format(Arg.Any<OrderDetailModel>()).Returns("text");
    }

    [Fact]
    public async Task Every_due_alert_is_sent_and_recorded()
    {
        _due.QueryAsync().Returns([_second, _first], [_first], []);
        _telegram.SendAsync("text", Arg.Any<CancellationToken>()).Returns(new TelegramSendResult(true, null, null));

        await SendAsync();

        await _telegram.Received(3).SendAsync("text", Arg.Any<CancellationToken>());
        await _record.Received(1).ExecuteAsync(_second, null);
        await _record.Received(2).ExecuteAsync(_first, null);
    }

    [Fact]
    public async Task A_failure_is_delayed_and_ends_the_round()
    {
        _due.QueryAsync().Returns([_second, _first]);
        _telegram.SendAsync("text", Arg.Any<CancellationToken>()).Returns(new TelegramSendResult(false, null, "HttpRequestException"));

        await SendAsync();

        await _telegram.Received(1).SendAsync("text", Arg.Any<CancellationToken>());
        await _record.Received(1).ExecuteAsync(_second, TimeSpan.FromSeconds(120));
        await _record.DidNotReceive().ExecuteAsync(_first, Arg.Any<TimeSpan?>());
    }

    private Task SendAsync() => new OrderAlertSender(
        _due, _orders, _record, _formatter, _telegram, new TelegramRetryPolicy(), NullLogger<OrderAlertSender>.Instance)
        .SendDueAsync(TestContext.Current.CancellationToken);
}
