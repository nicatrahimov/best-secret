using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

public interface IGetBirMarketStoresQuery
{
    Task<ImmutableList<BirMarketStore>> QueryAsync();
}
