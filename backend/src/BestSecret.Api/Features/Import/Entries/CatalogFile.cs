using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.Entries;

internal sealed record CatalogFile(ImmutableList<CategoryEntry> Categories, ImmutableList<ProductEntry> Products);
