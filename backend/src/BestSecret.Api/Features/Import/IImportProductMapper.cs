using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;
using BestSecret.Products.Models;

namespace BestSecret.Api.Features.Import;

internal interface IImportProductMapper
{
    SaveProductModel Map(ProductEntry entry, ImportCatalogState state, AdminProductModel? existing, ImmutableList<string>.Builder warnings);
}
