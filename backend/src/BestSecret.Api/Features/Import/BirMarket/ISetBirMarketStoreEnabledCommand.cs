namespace BestSecret.Api.Features.Import.BirMarket;

public interface ISetBirMarketStoreEnabledCommand
{
    Task<bool> ExecuteAsync(Guid id, bool isEnabled);
}
