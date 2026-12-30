namespace BestSecret.Orders.Models;

public sealed record OrderLineModel(
    string Brand,
    string NameAz,
    string NameEn,
    string SlugAz,
    string SlugEn,
    string? Volume,
    string? ColorAz,
    string? ColorEn,
    string? ColorCode,
    decimal Price,
    decimal? SalePrice,
    int DiscountPercent,
    int Quantity,
    decimal LineTotal);
