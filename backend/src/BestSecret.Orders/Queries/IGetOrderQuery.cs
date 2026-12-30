using BestSecret.Orders.Models;

namespace BestSecret.Orders.Queries;

public interface IGetOrderQuery
{
    Task<OrderDetailModel?> QueryAsync(Guid orderId);
}
