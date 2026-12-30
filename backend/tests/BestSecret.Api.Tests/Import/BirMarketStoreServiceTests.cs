using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;
using NSubstitute;

namespace BestSecret.Api.Tests.Import;

public sealed class BirMarketStoreServiceTests
{
    [Theory]
    [InlineData("http://birmarket.az/merchant/123-shop")]
    [InlineData("https://example.com/merchant/123-shop")]
    [InlineData("https://birmarket.az/product/123-shop")]
    [InlineData("https://birmarket.az/merchant/123-shop?page=2")]
    public async Task Rejects_non_merchant_or_untrusted_urls(string url)
    {
        var transactions = Substitute.For<IBestSecretTransactionFactory>();
        var service = new BirMarketStoreService(Substitute.For<IBestSecretQuery<BirMarketStore>>(), transactions);
        await Assert.ThrowsAsync<BirMarketStoreValidationException>(() => service.ExecuteAsync(new SaveBirMarketStoreRequest("Store", url)));
        await transactions.DidNotReceive().BeginAsync();
    }

    [Fact]
    public async Task Creates_enabled_store_and_can_disable_it()
    {
        var transactions = Substitute.For<IBestSecretTransactionFactory>();
        var transaction = Substitute.For<IBestSecretTransaction>();
        transactions.BeginAsync().Returns(transaction);
        transaction.ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>()).Returns(1);
        var service = new BirMarketStoreService(Substitute.For<IBestSecretQuery<BirMarketStore>>(), transactions);
        var store = await service.ExecuteAsync(new SaveBirMarketStoreRequest(" New shop ", "https://birmarket.az/merchant/123-shop/"));
        Assert.Equal("New shop", store.Name);
        Assert.Equal("https://birmarket.az/merchant/123-shop", store.CatalogUrl);
        Assert.True(store.IsEnabled);
        Assert.True(await service.ExecuteAsync(store.Id, false));
        await transaction.Received(2).CommitAsync();
    }

    [Fact]
    public async Task Priority_is_validated_and_saved_without_triggering_sync()
    {
        var transactions = Substitute.For<IBestSecretTransactionFactory>();
        var transaction = Substitute.For<IBestSecretTransaction>();
        transactions.BeginAsync().Returns(transaction);
        transaction.ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>()).Returns(1);
        var service = new BirMarketStoreService(Substitute.For<IBestSecretQuery<BirMarketStore>>(), transactions);
        var id = Guid.CreateVersion7();
        await Assert.ThrowsAsync<BirMarketStoreValidationException>(() => service.ExecuteAsync(id, 0));
        Assert.True(await service.ExecuteAsync(id, 1));
        await transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("SET priority")), Arg.Any<object?>());
        await transaction.Received(1).CommitAsync();
    }
}
