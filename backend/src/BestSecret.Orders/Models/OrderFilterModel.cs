namespace BestSecret.Orders.Models;

public sealed record OrderFilterModel(OrderStatus? Status, string? Search, int Page, int PageSize);
