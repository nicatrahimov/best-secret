using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

public interface IGetBirMarketSyncWarningsQuery
{
    Task<ImmutableList<BirMarketSyncWarning>> QueryAsync();
}
