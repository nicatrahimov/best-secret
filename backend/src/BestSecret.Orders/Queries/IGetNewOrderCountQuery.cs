namespace BestSecret.Orders.Queries;

public interface IGetNewOrderCountQuery
{
    Task<int> QueryAsync();
}
