namespace BestSecret.Api.Features.Import.BirMarket;

public interface ISaveBirMarketStoreCommand
{
    Task<BirMarketStore> ExecuteAsync(SaveBirMarketStoreRequest request);
}
