using System.Collections.Immutable;

namespace BestSecret.CatalogScraper;

internal sealed record DemoCleanupReport(bool DryRun, ImmutableList<DemoProductRow> Products, ImmutableList<DemoCategoryRow> Categories,
    ImmutableList<string> ImageCleanupErrors);
