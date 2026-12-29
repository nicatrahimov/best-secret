using BestSecret.Api.Features.Import.Entries;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Products.Commands;
using BestSecret.Sql.Transactions;
using NSubstitute;

namespace BestSecret.Api.Tests.Import;

public sealed class BirMarketVariantAppenderTests
{
    [Fact]
    public async Task Appends_new_size_without_rewriting_existing_variants()
    {
        var transaction = Substitute.For<IBestSecretTransaction>();
        var factory = Substitute.For<IBestSecretTransactionFactory>();
        factory.BeginAsync().Returns(transaction);
        transaction.QuerySingleOrDefaultAsync<bool>(Arg.Any<string>(), Arg.Any<object?>()).Returns(true);
        transaction.QueryAsync<BirMarketVariantRow>(Arg.Any<string>(), Arg.Any<object?>()).Returns([new BirMarketVariantRow(Guid.CreateVersion7(), "100 ml", null)]);
        var rebuild = Substitute.For<IRebuildProductsSearchTextCommand>();
        var productId = Guid.CreateVersion7();
        var appender = new BirMarketVariantAppender(factory, new BirMarketVariantIdentity(), rebuild);
        var added = await appender.ExecuteAsync(productId, Variant("50 ml"), CancellationToken.None);
        Assert.NotNull(added);
        await transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("INSERT INTO product_variants")), Arg.Any<object?>());
        await transaction.DidNotReceive().ExecuteAsync(Arg.Is<string>(sql => sql.Contains("UPDATE product_variants")), Arg.Any<object?>());
        await rebuild.Received(1).ExecuteAsync(Arg.Is<System.Collections.Immutable.ImmutableList<Guid>>(ids => ids.Count == 1 && ids[0] == productId));
    }

    [Fact]
    public async Task Existing_size_is_not_duplicated_even_with_different_spacing()
    {
        var transaction = Substitute.For<IBestSecretTransaction>();
        var factory = Substitute.For<IBestSecretTransactionFactory>();
        factory.BeginAsync().Returns(transaction);
        transaction.QuerySingleOrDefaultAsync<bool>(Arg.Any<string>(), Arg.Any<object?>()).Returns(true);
        transaction.QueryAsync<BirMarketVariantRow>(Arg.Any<string>(), Arg.Any<object?>()).Returns([new BirMarketVariantRow(Guid.CreateVersion7(), "100 ml", null)]);
        var appender = new BirMarketVariantAppender(factory, new BirMarketVariantIdentity(), Substitute.For<IRebuildProductsSearchTextCommand>());
        Assert.Null(await appender.ExecuteAsync(Guid.CreateVersion7(), Variant("100ml"), CancellationToken.None));
        await transaction.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>());
    }

    private VariantEntry Variant(string volume) => new(volume, null, null, null, null, 30m, null, false, true);
}
