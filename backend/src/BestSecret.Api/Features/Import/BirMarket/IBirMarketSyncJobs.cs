namespace BestSecret.Api.Features.Import.BirMarket;

public interface IBirMarketSyncJobs
{
    BirMarketSyncStatus Query();
    BirMarketSyncStatus Start();
    BirMarketSyncStatus StartRetry();
}
