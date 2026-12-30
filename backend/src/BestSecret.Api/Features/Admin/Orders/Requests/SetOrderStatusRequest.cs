using System.ComponentModel.DataAnnotations;
using BestSecret.Orders.Models;

namespace BestSecret.Api.Features.Admin.Orders.Requests;

public sealed record SetOrderStatusRequest
{
    [Required]
    [EnumDataType(typeof(OrderStatus))]
    public OrderStatus? Status { get; init; }
}
