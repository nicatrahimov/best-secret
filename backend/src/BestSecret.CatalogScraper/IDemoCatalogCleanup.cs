using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.CatalogScraper;

internal interface IDemoCatalogCleanup
{
    Task<DemoCleanupReport> ExecuteAsync(ImmutableList<CategoryEntry> definitions, ImmutableList<string> references, bool dryRun, CancellationToken cancellationToken);
}
