using BestSecret.Common.Exceptions;

namespace BestSecret.Orders.Exceptions;

public sealed class OrderNotFoundException(Guid orderId) : NotFoundException($"Order {orderId} was not found.")
{
    public Guid OrderId { get; } = orderId;
}
