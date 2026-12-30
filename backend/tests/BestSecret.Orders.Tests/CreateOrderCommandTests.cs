using System.Collections.Immutable;
using BestSecret.Orders.Exceptions;
using BestSecret.Orders.Implementation.Commands;
using BestSecret.Orders.Implementation.Commands.Rows;
using BestSecret.Orders.Implementation.Validators;
using BestSecret.Orders.Models;
using BestSecret.Products.Models;
using BestSecret.Products.Queries;
using BestSecret.Settings.Queries;
using BestSecret.Sql.Transactions;
using NSubstitute;

namespace BestSecret.Orders.Tests;

public sealed class CreateOrderCommandTests
{
    private readonly IValidateCartQuery _cart = Substitute.For<IValidateCartQuery>();
    private readonly IBestSecretTransaction _transaction = Substitute.For<IBestSecretTransaction>();
    private readonly IBestSecretTransactionFactory _transactions = Substitute.For<IBestSecretTransactionFactory>();
    private readonly Guid _variantId = Guid.CreateVersion7();
    private readonly CreateOrderModel _order;

    public CreateOrderCommandTests()
    {
        _order = new CreateOrderModel(Guid.CreateVersion7(), [new CartLineModel(_variantId, 2)], null, "az", 160);
        _transactions.BeginAsync().Returns(_transaction);
        Cart(CartLineStatus.Ok, 160);
    }

    [Fact]
    public async Task A_new_order_is_saved_with_its_number()
    {
        _transaction.QuerySingleOrDefaultAsync<long?>(Arg.Any<string>(), Arg.Any<object?>()).Returns(1001L);

        var receipt = await Command().ExecuteAsync(_order);

        Assert.Equal(new OrderReceiptModel(1001, true), receipt);
        await _transaction.Received(1).CommitAsync();
    }

    [Fact]
    public async Task A_changed_total_is_a_conflict()
    {
        await Assert.ThrowsAsync<OrderConflictException>(() => Command().ExecuteAsync(_order with { ExpectedTotal = 150 }));
        await _transactions.DidNotReceive().BeginAsync();
    }

    [Theory]
    [InlineData(CartLineStatus.OutOfStock)]
    [InlineData(CartLineStatus.NotFound)]
    public async Task An_order_without_available_products_is_a_conflict(CartLineStatus status)
    {
        Cart(status, 0);

        await Assert.ThrowsAsync<OrderConflictException>(() => Command().ExecuteAsync(_order with { ExpectedTotal = 0 }));
        await _transactions.DidNotReceive().BeginAsync();
    }

    [Fact]
    public async Task Repeating_an_order_returns_it_without_a_new_alert()
    {
        Existing("new", "+994501234567", 160, 2);

        var receipt = await Command().ExecuteAsync(_order with { Phone = "0501234567" });

        Assert.Equal(new OrderReceiptModel(1001, false), receipt);
        await _transaction.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>());
    }

    [Fact]
    public async Task Repeating_without_a_phone_keeps_the_saved_one()
    {
        Existing("new", "+994501234567", 160, 2);

        Assert.False((await Command().ExecuteAsync(_order)).AlertRequested);
        await _transaction.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>());
    }

    [Fact]
    public async Task Adding_a_phone_updates_the_order_and_asks_for_an_alert()
    {
        Existing("new", null, 160, 2);

        var receipt = await Command().ExecuteAsync(_order with { Phone = "0501234567" });

        Assert.Equal(new OrderReceiptModel(1001, true), receipt);
        await _transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("SET phone")), Arg.Any<object?>());
        await _transaction.Received(1).CommitAsync();
    }

    [Theory]
    [InlineData("cancelled", 160, 2)]
    [InlineData("confirmed", 160, 2)]
    [InlineData("new", 150, 2)]
    [InlineData("new", 160, 3)]
    public async Task A_key_of_a_different_or_handled_order_is_a_conflict(string status, int total, int quantity)
    {
        Existing(status, null, total, quantity);

        await Assert.ThrowsAsync<OrderConflictException>(() => Command().ExecuteAsync(_order));
        await _transaction.DidNotReceive().CommitAsync();
    }

    private CreateOrderCommand Command() =>
        new(new OrderValidator(new PhoneNormalizer()), _cart, Substitute.For<IGetStoreSettingsQuery>(), _transactions);

    private void Existing(string status, string? phone, decimal total, int quantity)
    {
        _transaction.QuerySingleOrDefaultAsync<ExistingOrderRow>(Arg.Any<string>(), Arg.Any<object?>())
            .Returns(new ExistingOrderRow(Guid.CreateVersion7(), 1001, status, phone, total));
        _transaction.QueryAsync<ExistingOrderLineRow>(Arg.Any<string>(), Arg.Any<object?>())
            .Returns(ImmutableList.Create(new ExistingOrderLineRow(_variantId, quantity)));
    }

    private void Cart(CartLineStatus status, decimal total) => _cart.QueryAsync(Arg.Any<ImmutableList<CartLineModel>>())
        .Returns(new CartValidationModel(
            [new CartLineResultModel(_variantId, 2, status, Guid.CreateVersion7(), "az", "en", "Dior", "Ad", "Name", null, null, null, null, null, 100, 80, 20, total)],
            total, total, 0));
}
