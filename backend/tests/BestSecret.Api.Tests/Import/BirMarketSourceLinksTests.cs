using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;
using NSubstitute;
using System.Text.Json;

namespace BestSecret.Api.Tests.Import;

public sealed class BirMarketSourceLinksTests
{
    [Fact]
    public async Task Price_uses_highest_priority_enabled_store_even_if_listed_last()
    {
        var transaction = Substitute.For<IBestSecretTransaction>();
        var factory = Substitute.For<IBestSecretTransactionFactory>();
        factory.BeginAsync().Returns(transaction);
        var preferred = new BirMarketStore(Guid.CreateVersion7(), "A", "https://birmarket.az/merchant/1-a", true, 1);
        var other = new BirMarketStore(Guid.CreateVersion7(), "B", "https://birmarket.az/merchant/2-b", true, 2);
        var disabled = new BirMarketStore(Guid.CreateVersion7(), "C", "https://birmarket.az/merchant/3-c", false, 1);
        transaction.QueryAsync<BirMarketStore>(Arg.Any<string>(), Arg.Any<object?>()).Returns([preferred, disabled, other]);
        transaction.QueryAsync<BirMarketSourceLink>(Arg.Any<string>(), Arg.Any<object?>()).Returns([]);
        transaction.QueryAsync<bool>(Arg.Any<string>(), Arg.Any<object?>()).Returns([]);
        transaction.ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>()).Returns(1);
        var links = new BirMarketSourceLinks(Substitute.For<IBestSecretQuery<BirMarketSourceLink>>(), factory);
        var variant = Guid.CreateVersion7();
        await links.ExecuteAsync([new MerchantSnapshot(preferred.Id, ["1"]), new MerchantSnapshot(other.Id, ["1"])],
            [new("1", new Uri("https://birmarket.az/product/1-x"), 10, null, other.Name, other.Id),
             new("1", new Uri("https://birmarket.az/product/1-x"), 100, 80, preferred.Name, preferred.Id),
             new("1", new Uri("https://birmarket.az/product/1-x"), 1, null, disabled.Name, disabled.Id)],
            new Dictionary<string, Guid> { ["1"] = variant }, true, CancellationToken.None);
        await transaction.Received(2).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("INSERT INTO birmarket_source_links")),
            Arg.Is<object>(parameters => JsonSerializer.SerializeToElement(parameters).GetProperty("productUrl").GetString() == "https://birmarket.az/product/1-x"));
        await transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("SET price = d.price")),
            Arg.Is<object>(parameters => JsonSerializer.SerializeToElement(parameters).GetProperty("prices")[0].GetDecimal() == 100 &&
                JsonSerializer.SerializeToElement(parameters).GetProperty("sales")[0].GetDecimal() == 80));
    }

    [Fact]
    public async Task Disabled_store_is_not_marked_missing_and_legacy_cleanup_is_suppressed()
    {
        var transaction = Substitute.For<IBestSecretTransaction>();
        var factory = Substitute.For<IBestSecretTransactionFactory>();
        factory.BeginAsync().Returns(transaction);
        var enabled = new BirMarketStore(Guid.CreateVersion7(), "A", "https://birmarket.az/merchant/1-a", true);
        var disabled = new BirMarketStore(Guid.CreateVersion7(), "B", "https://birmarket.az/merchant/2-b", false);
        transaction.QueryAsync<BirMarketStore>(Arg.Any<string>(), Arg.Any<object?>()).Returns([enabled, disabled]);
        transaction.QueryAsync<BirMarketSourceLink>(Arg.Any<string>(), Arg.Any<object?>()).Returns([]);
        transaction.QueryAsync<bool>(Arg.Any<string>(), Arg.Any<object?>()).Returns([]);
        transaction.ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>()).Returns(1);
        var links = new BirMarketSourceLinks(Substitute.For<IBestSecretQuery<BirMarketSourceLink>>(), factory);
        var result = await links.ExecuteAsync([new MerchantSnapshot(enabled.Id, ["1"])], [], new Dictionary<string, Guid>(), true, CancellationToken.None);
        Assert.True(result.AbsenceApplied);
        await transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("UPDATE birmarket_source_links")), Arg.Any<object?>());
        await transaction.DidNotReceive().ExecuteAsync(Arg.Is<string>(sql => sql.Contains("UPDATE product_variants")), Arg.Any<object?>());
        await transaction.Received(1).CommitAsync();
    }

    [Fact]
    public async Task Large_catalog_drop_suppresses_missing_updates()
    {
        var transaction = Substitute.For<IBestSecretTransaction>();
        var factory = Substitute.For<IBestSecretTransactionFactory>();
        factory.BeginAsync().Returns(transaction);
        var store = new BirMarketStore(Guid.CreateVersion7(), "A", "https://birmarket.az/merchant/1-a", true);
        transaction.QueryAsync<BirMarketStore>(Arg.Any<string>(), Arg.Any<object?>()).Returns([store]);
        transaction.QueryAsync<BirMarketSourceLink>(Arg.Any<string>(), Arg.Any<object?>()).Returns([.. Enumerable.Range(1, 25).Select(index => new BirMarketSourceLink(store.Id, index.ToString(), Guid.CreateVersion7(), true))]);
        transaction.QueryAsync<bool>(Arg.Any<string>(), Arg.Any<object?>()).Returns([]);
        var links = new BirMarketSourceLinks(Substitute.For<IBestSecretQuery<BirMarketSourceLink>>(), factory);
        var result = await links.ExecuteAsync([new MerchantSnapshot(store.Id, ["1"])], [], new Dictionary<string, Guid>(), true, CancellationToken.None);
        Assert.False(result.AbsenceApplied);
        await transaction.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>());
    }
}
