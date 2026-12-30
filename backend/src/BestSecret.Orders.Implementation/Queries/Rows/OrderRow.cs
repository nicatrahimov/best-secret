namespace BestSecret.Orders.Implementation.Queries.Rows;

internal sealed record OrderRow(
    Guid Id,
    long Number,
    string Status,
    string? Phone,
    string Language,
    string CurrencyCode,
    decimal Subtotal,
    decimal Savings,
    decimal Total,
    DateTime CreatedAt,
    DateTime StatusChangedAt,
    DateTime? TelegramSentAt,
    bool AlertFailed);
