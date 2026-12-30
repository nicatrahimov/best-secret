using BestSecret.Orders.Models;

namespace BestSecret.Orders.Queries;

public interface IGetOrderPageQuery
{
    Task<OrderPageModel> QueryAsync(OrderFilterModel filter);
}
