using BestSecret.Orders.Models;

namespace BestSecret.Orders.Commands;

public interface ICreateOrderCommand
{
    Task<OrderReceiptModel> ExecuteAsync(CreateOrderModel model);
}
