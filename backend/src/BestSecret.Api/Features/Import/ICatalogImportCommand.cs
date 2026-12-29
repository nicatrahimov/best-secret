using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.Api.Features.Import;

internal interface ICatalogImportCommand
{
    Task<ImportReport> ExecuteAsync(string path, bool dryRun, CancellationToken cancellationToken, bool onlyNew = false);
    Task<ImportReport> ExecuteAsync(CatalogFile catalog, CancellationToken cancellationToken);
}
