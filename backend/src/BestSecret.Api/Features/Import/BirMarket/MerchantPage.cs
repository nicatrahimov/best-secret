using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record MerchantPage(ImmutableList<MerchantListing> Listings, int LastPage)
{
    public ImmutableList<string> ObservedProductIds { get; init; } = [];
}
