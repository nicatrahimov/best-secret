using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

public sealed record BirMarketSyncResult(int Stores, int Listings, int AddedProducts, int AddedVariants, int AvailableVariants,
    int UnavailableVariants, int Skipped, bool AbsenceApplied, ImmutableList<string> Issues)
{
    public int FailedImports { get; init; }
    public int RepairedProducts { get; init; }
    public bool RetryOnly { get; init; }
}
