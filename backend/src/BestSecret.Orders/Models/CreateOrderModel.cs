using System.Collections.Immutable;
using BestSecret.Products.Models;

namespace BestSecret.Orders.Models;

/// <param name="ClientKey">Made by the browser for one cart; repeating it returns the same order.</param>
/// <param name="ExpectedTotal">The total the shopper saw.</param>
public sealed record CreateOrderModel(
    Guid ClientKey,
    ImmutableList<CartLineModel> Lines,
    string? Phone,
    string Language,
    decimal ExpectedTotal);
