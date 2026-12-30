using System.Collections.Immutable;
using BestSecret.Products.Exceptions;
using BestSecret.Products.Implementation.Commands;
using BestSecret.Products.Implementation.Commands.Rows;
using BestSecret.Products.Implementation.Validators;
using BestSecret.Products.Models;
using BestSecret.Sql.Transactions;
using NSubstitute;

namespace BestSecret.Products.Tests.Commands;

public sealed class BulkEditProductsCommandTests
{
    private readonly IBestSecretTransactionFactory _factory = Substitute.For<IBestSecretTransactionFactory>();
    private readonly IBestSecretTransaction _transaction = Substitute.For<IBestSecretTransaction>();
    private readonly IProductSearchTextRebuilder _search = Substitute.For<IProductSearchTextRebuilder>();
    private readonly BulkEditProductsCommand _command;
    private readonly Guid _first = Guid.CreateVersion7();
    private readonly Guid _second = Guid.CreateVersion7();

    public BulkEditProductsCommandTests()
    {
        _factory.BeginAsync().Returns(_transaction);
        _command = new BulkEditProductsCommand(_factory, new ActiveProductRules(), _search);
    }

    [Fact]
    public async Task Empty_selection_or_no_changes_are_rejected()
    {
        await Assert.ThrowsAsync<ProductValidationException>(() => _command.ExecuteAsync(new([], true, null, null, false, false)));
        await Assert.ThrowsAsync<ProductValidationException>(() => _command.ExecuteAsync(new([_first], null, null, null, false, false)));
        await _factory.DidNotReceive().BeginAsync();
    }

    [Fact]
    public async Task Incomplete_activation_is_atomic()
    {
        _transaction.QueryAsync<BulkEditProductRow>(Arg.Any<string>(), Arg.Any<object?>()).Returns(
            ImmutableList.Create(new BulkEditProductRow(_first, "Ad", "Name", false, 1, 1, true),
                new BulkEditProductRow(_second, "", "Incomplete", false, 1, 1, false)));

        var exception = await Assert.ThrowsAsync<ProductValidationException>(() =>
            _command.ExecuteAsync(new([_first, _second], true, null, null, false, false)));

        Assert.Contains(_second.ToString(), exception.Errors.Keys);
        await _transaction.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>());
        await _transaction.DidNotReceive().CommitAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Assignments_are_added_or_replaced_and_search_is_rebuilt_inside_transaction(bool replace)
    {
        _transaction.QueryAsync<BulkEditProductRow>(Arg.Any<string>(), Arg.Any<object?>()).Returns(
            ImmutableList.Create(new BulkEditProductRow(_first, "Ad", "Name", false, 0, 0, true),
                new BulkEditProductRow(_second, "Ad 2", "Name 2", false, 0, 0, true)));
        _transaction.QuerySingleOrDefaultAsync<bool>(Arg.Any<string>(), Arg.Any<object?>()).Returns(true);

        Assert.Equal(2, await _command.ExecuteAsync(new([_first, _second], true, Guid.CreateVersion7(), Guid.CreateVersion7(), replace, replace)));

        await _transaction.Received(1).LockCatalogAsync();
        await _transaction.Received(replace ? 1 : 0).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("DELETE FROM product_categories")), Arg.Any<object?>());
        await _transaction.Received(replace ? 1 : 0).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("DELETE FROM product_audiences")), Arg.Any<object?>());
        await _transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("INSERT INTO product_categories")), Arg.Any<object?>());
        await _transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("INSERT INTO product_audiences")), Arg.Any<object?>());
        await _search.Received(1).ExecuteAsync(_transaction, Arg.Is<ImmutableList<Guid>>(ids => ids.Count == 2 && ids.Contains(_first) && ids.Contains(_second)));
        await _transaction.Received(1).CommitAsync();
    }
}
