using System.Collections.Immutable;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;
using NSubstitute;

namespace BestSecret.Api.Tests.Import;

public sealed class BirMarketSyncWarningServiceTests
{
    private readonly IBestSecretQuery<BirMarketSyncWarning> _query = Substitute.For<IBestSecretQuery<BirMarketSyncWarning>>();
    private readonly IBestSecretTransactionFactory _transactions = Substitute.For<IBestSecretTransactionFactory>();

    [Fact]
    public async Task Recent_warnings_are_limited_and_sorted_newest_first()
    {
        var warning = new BirMarketSyncWarning(Guid.CreateVersion7(), Guid.CreateVersion7(), "error", "Failed", DateTime.UtcNow);
        _query.QueryAsync(Arg.Any<string>()).Returns(ImmutableList.Create(warning));
        var service = new BirMarketSyncWarningService(_query, _transactions);

        Assert.Equal(warning, Assert.Single(await service.QueryAsync()));
        await _query.Received(1).QueryAsync(Arg.Is<string>(sql => sql.Contains("ORDER BY occurred_at DESC, id DESC LIMIT 50")));
    }

    [Fact]
    public async Task Empty_warnings_do_not_open_a_transaction()
    {
        var service = new BirMarketSyncWarningService(_query, _transactions);
        await service.ExecuteAsync(Guid.CreateVersion7(), "warning", []);
        await _transactions.DidNotReceive().BeginAsync();
    }

    [Fact]
    public async Task Saves_all_messages_in_one_transaction()
    {
        var transaction = Substitute.For<IBestSecretTransaction>();
        _transactions.BeginAsync().Returns(transaction);
        var service = new BirMarketSyncWarningService(_query, _transactions);
        await service.ExecuteAsync(Guid.CreateVersion7(), "warning", ["Image failed", "Name missing"]);
        await transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("INSERT INTO birmarket_sync_warnings")), Arg.Any<object>());
        await transaction.Received(1).CommitAsync();
    }
}
