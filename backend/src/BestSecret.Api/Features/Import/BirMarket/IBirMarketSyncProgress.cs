namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IBirMarketSyncProgress
{
    void Report(string stage, int? processed = null, int? total = null);
}
