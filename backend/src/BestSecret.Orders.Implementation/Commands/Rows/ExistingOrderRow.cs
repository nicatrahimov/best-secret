namespace BestSecret.Orders.Implementation.Commands.Rows;

internal sealed record ExistingOrderRow(Guid Id, long Number, string Status, string? Phone, decimal Total);
