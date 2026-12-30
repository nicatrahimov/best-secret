using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

internal interface ISaveBirMarketSyncWarningsCommand
{
    Task ExecuteAsync(Guid jobId, string severity, ImmutableList<string> messages);
}
