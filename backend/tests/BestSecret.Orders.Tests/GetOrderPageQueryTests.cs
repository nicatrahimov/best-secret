using System.Collections.Immutable;
using BestSecret.Orders.Implementation.Queries;
using BestSecret.Orders.Models;
using BestSecret.Sql.Queries;
using NSubstitute;

namespace BestSecret.Orders.Tests;

public sealed class GetOrderPageQueryTests
{
    [Theory]
    [InlineData("№1042", "1042")]
    [InlineData("050 123 45 67", "501234567")]
    [InlineData("+994 50", "99450")]
    [InlineData("abc", "")]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    public async Task Search_uses_only_the_digits(string? search, string? expected)
    {
        object? parameters = null;
        var count = Substitute.For<IBestSecretSingleOrDefaultQuery<int>>();
        var items = Substitute.For<IBestSecretQuery<OrderListItemModel>>();
        items.QueryAsync(Arg.Any<string>(), Arg.Do<object?>(value => parameters = value)).Returns(ImmutableList<OrderListItemModel>.Empty);

        var page = await new GetOrderPageQuery(count, items).QueryAsync(new OrderFilterModel(OrderStatus.Cancelled, search, 0, 1000));

        Assert.Equal((1, 100), (page.Page, page.PageSize));
        Assert.Equal(expected, parameters!.GetType().GetProperty("digits")!.GetValue(parameters));
        Assert.Equal("cancelled", parameters.GetType().GetProperty("status")!.GetValue(parameters));
    }
}
