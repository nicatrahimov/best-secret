using BestSecret.Orders.Exceptions;
using BestSecret.Orders.Implementation.Validators;
using BestSecret.Orders.Models;
using BestSecret.Products.Models;

namespace BestSecret.Orders.Tests;

public sealed class OrderValidatorTests
{
    private readonly OrderValidator _validator = new(new PhoneNormalizer());
    private readonly CreateOrderModel _order = new(Guid.CreateVersion7(), [new CartLineModel(Guid.CreateVersion7(), 1)], null, "az", 10);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_missing_phone_is_allowed(string? phone) => Assert.Null(_validator.Validate(_order with { Phone = phone }).Phone);

    [Fact]
    public void A_phone_is_normalized() => Assert.Equal("+994501234567", _validator.Validate(_order with { Phone = "050 123 45 67" }).Phone);

    [Fact]
    public void Every_invalid_field_is_reported()
    {
        var exception = Assert.Throws<OrderValidationException>(() =>
            _validator.Validate(new CreateOrderModel(Guid.Empty, [], "123", "ru", 0)));

        Assert.Equal(["clientKey", "language", "lines", "phone"], exception.Errors.Keys.Order());
    }
}
