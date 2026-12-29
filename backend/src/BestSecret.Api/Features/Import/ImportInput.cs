using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import;

internal sealed record ImportInput(CatalogFile Catalog, ImmutableList<ImportItemResult> Errors);
