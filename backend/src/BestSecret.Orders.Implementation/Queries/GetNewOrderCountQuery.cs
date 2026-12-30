using BestSecret.Orders.Queries;
using BestSecret.Sql.Queries;

namespace BestSecret.Orders.Implementation.Queries;

internal sealed class GetNewOrderCountQuery(IBestSecretSingleOrDefaultQuery<int> query) : IGetNewOrderCountQuery
{
    public Task<int> QueryAsync() => query.QueryAsync("SELECT COUNT(*)::int FROM orders WHERE status = 'new'");
}
