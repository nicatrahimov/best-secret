using BestSecret.Orders.Models;

namespace BestSecret.Orders.Commands;

public interface ISetOrderStatusCommand
{
    Task ExecuteAsync(Guid orderId, OrderStatus status);
}
