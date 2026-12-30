using System.Collections.Immutable;
using BestSecret.Orders.Models;

namespace BestSecret.Orders.Queries;

public interface IGetDueOrderAlertsQuery
{
    Task<ImmutableList<OrderAlertModel>> QueryAsync();
}
