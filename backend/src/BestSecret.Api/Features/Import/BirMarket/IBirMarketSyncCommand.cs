namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IBirMarketSyncCommand
{
    Task<BirMarketSyncResult> ExecuteAsync(CancellationToken cancellationToken);
}
