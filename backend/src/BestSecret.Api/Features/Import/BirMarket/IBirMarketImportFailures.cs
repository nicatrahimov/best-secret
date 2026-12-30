using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

public interface IBirMarketImportFailures
{
    Task<ImmutableList<BirMarketFailedImport>> QueryAsync();
    Task<ImmutableList<string>> QueryRepairReferencesAsync();
    Task SaveAsync(ImmutableList<BirMarketImportFailure> failures, ImmutableList<string> processedSources);
}
