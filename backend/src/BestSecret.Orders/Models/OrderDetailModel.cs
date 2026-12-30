using System.Collections.Immutable;

namespace BestSecret.Orders.Models;

public sealed record OrderDetailModel(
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
    bool AlertFailed,
    ImmutableList<OrderLineModel> Lines);
