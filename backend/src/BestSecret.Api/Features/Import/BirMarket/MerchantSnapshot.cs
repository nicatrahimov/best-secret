using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record MerchantSnapshot(Guid StoreId, ImmutableList<string> ObservedProductIds);
