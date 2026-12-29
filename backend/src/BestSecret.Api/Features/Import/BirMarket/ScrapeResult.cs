using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record ScrapeResult(CatalogFile Catalog, int Listings, int DuplicateListings, int ExistingReferences,
    ImmutableList<ScrapeIssue> Issues, ImmutableList<MerchantListing> SelectedListings)
{
    public ImmutableList<MerchantListing> AllListings { get; init; } = [];
    public ImmutableList<ProductEntry> SourceEntries { get; init; } = [];
    public ImmutableList<MerchantSnapshot> Snapshots { get; init; } = [];
    public bool IsComplete { get; init; }
}
