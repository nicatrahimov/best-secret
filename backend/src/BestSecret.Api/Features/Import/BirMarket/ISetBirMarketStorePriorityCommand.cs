namespace BestSecret.Api.Features.Import.BirMarket;

public interface ISetBirMarketStorePriorityCommand
{
    Task<bool> ExecuteAsync(Guid id, int priority);
}
