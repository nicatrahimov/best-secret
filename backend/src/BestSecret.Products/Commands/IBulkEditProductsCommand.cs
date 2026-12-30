using BestSecret.Products.Models;

namespace BestSecret.Products.Commands;

public interface IBulkEditProductsCommand
{
    Task<int> ExecuteAsync(BulkEditProductsModel model);
}
