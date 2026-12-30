using System.Collections.Immutable;

namespace BestSecret.Orders.Models;

public sealed record OrderPageModel(ImmutableList<OrderListItemModel> Items, int Page, int PageSize, int TotalCount);
