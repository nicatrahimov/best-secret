namespace BestSecret.Orders.Models;

public sealed record OrderListItemModel(
    Guid Id,
    long Number,
    string Status,
    string? Phone,
    int ItemCount,
    decimal Total,
    string CurrencyCode,
    DateTime CreatedAt,
    bool AlertFailed);
