using System.Collections.Immutable;
using BestSecret.Sql.Transactions;

namespace BestSecret.Products.Implementation.Commands;

internal interface IProductSearchTextRebuilder
{
    Task<int> ExecuteAsync(IBestSecretTransaction transaction, ImmutableList<Guid> productIds);
}
