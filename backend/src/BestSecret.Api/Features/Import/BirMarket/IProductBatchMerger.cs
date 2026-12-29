using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IProductBatchMerger
{
    ImmutableList<ProductEntry> Merge(ImmutableList<ProductEntry> products);
}
