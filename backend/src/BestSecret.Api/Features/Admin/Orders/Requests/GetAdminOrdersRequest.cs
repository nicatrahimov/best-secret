using BestSecret.Orders.Models;
using Microsoft.AspNetCore.Mvc;

namespace BestSecret.Api.Features.Admin.Orders.Requests;

public sealed class GetAdminOrdersRequest
{
    private const int DefaultPageSize = 25;
    private const int MaxPageSize = 100;

    [FromQuery(Name = "status")] public OrderStatus? Status { get; init; }

    [FromQuery(Name = "search")] public string? Search { get; init; }

    [FromQuery(Name = "page")] public int? Page { get; init; }

    [FromQuery(Name = "pageSize")] public int? PageSize { get; init; }

    public OrderFilterModel ToFilter() => new(
        Status,
        Search,
        Math.Max(1, Page ?? 1),
        Math.Clamp(PageSize ?? DefaultPageSize, 1, MaxPageSize));
}
