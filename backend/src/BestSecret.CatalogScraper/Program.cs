using System.Collections.Immutable;
using System.Data.Common;
using System.Text.Json;
using BestSecret.Api;
using BestSecret.Api.Features.Import;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.CatalogScraper;
using BestSecret.Sql.Queries;
using DotNetEnv;
using DotNetEnv.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;

const string usage = "Usage: BestSecret.CatalogScraper [--apply | --fetch-only] [--max-pages <1-500>] [--output <path>] [--from-catalog <path>] [--prefer-trend]\n       BestSecret.CatalogScraper --clear-demo [--apply]";
var apply = false;
var fetchOnly = false;
var preferTrend = false;
var clearDemo = false;
var maxPages = 500;
var output = Path.GetFullPath("artifacts/birmarket/catalog.json");
string? fromCatalog = null;
for (var index = 0; index < args.Length; index++)
{
    switch (args[index])
    {
        case "--help":
        case "-h":
            Console.WriteLine(usage);
            return 0;
        case "--apply": apply = true; break;
        case "--fetch-only": fetchOnly = true; break;
        case "--prefer-trend": preferTrend = true; break;
        case "--clear-demo": clearDemo = true; break;
        case "--max-pages" when index + 1 < args.Length && int.TryParse(args[index + 1], out var pages) && pages is >= 1 and <= 500:
            maxPages = pages;
            index++;
            break;
        case "--output" when index + 1 < args.Length && !args[index + 1].StartsWith('-'):
            output = Path.GetFullPath(args[++index]);
            break;
        case "--from-catalog" when index + 1 < args.Length && !args[index + 1].StartsWith('-'):
            fromCatalog = Path.GetFullPath(args[++index]);
            break;
        default:
            Console.Error.WriteLine(usage);
            return 2;
    }
}
if ((fetchOnly && (apply || fromCatalog is not null)) || (clearDemo && (fetchOnly || fromCatalog is not null || preferTrend || maxPages != 500)))
{
    Console.Error.WriteLine(usage);
    return 2;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) => { eventArgs.Cancel = true; cancellation.Cancel(); };
var logger = ServiceRegistrator.SetupLogging("scraper");
try
{
    // Use the same content root as the API in development, so imported images are visible to the storefront.
    var apiRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("BESTSECRET_API_CONTENT_ROOT") ?? "backend/src/BestSecret.Api");
    if (!fetchOnly && !Directory.Exists(apiRoot))
    {
        throw new InvalidOperationException("Run from the repository root or set BESTSECRET_API_CONTENT_ROOT to the API content root.");
    }
    var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
    {
        ContentRootPath = fetchOnly ? Directory.GetCurrentDirectory() : apiRoot,
        EnvironmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environments.Development
    });
    builder.Logging.ClearProviders().AddNLog();
    builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
    if (!fetchOnly && builder.Environment.IsDevelopment())
    {
        builder.Configuration.AddDotNetEnv(".env", LoadOptions.TraversePath()).AddEnvironmentVariables();
    }
    if (clearDemo)
    {
        var connection = new DbConnectionStringBuilder { ConnectionString = builder.Configuration["Database:ConnectionString"] ?? string.Empty };
        if (!builder.Environment.IsDevelopment() || !connection.TryGetValue("Host", out var dbHost) ||
            dbHost is not string hostName || hostName.ToLowerInvariant() is not ("localhost" or "127.0.0.1" or "::1") ||
            !connection.TryGetValue("Database", out var database) || !string.Equals(database?.ToString(), "bestsecret", StringComparison.Ordinal) ||
            !connection.TryGetValue("Port", out var port) || port?.ToString() != "5433")
        {
            throw new InvalidOperationException("Demo cleanup is restricted to the local Development bestsecret database on port 5433.");
        }
    }
    builder.Services.AddBirMarketScraper();
    builder.Services.AddTransient<IDemoCatalogCleanup, DemoCatalogCleanup>();
    if (!fetchOnly) builder.Services.AddCatalogImport().AddBirMarketStoreServices();
    using var host = builder.Build();
    await using var scope = host.Services.CreateAsyncScope();
    var services = scope.ServiceProvider;
    if (clearDemo)
    {
        var cleanup = await services.GetRequiredService<IDemoCatalogCleanup>().ExecuteAsync(LegacyDemoCatalog.Categories, LegacyDemoCatalog.References, !apply, cancellation.Token);
        logger.LogInformation("{Mode}: {Products} demo products, {Categories} unused demo categories.",
            cleanup.DryRun ? "Preview" : "Deleted", cleanup.Products.Count, cleanup.Categories.Count);
        foreach (var product in cleanup.Products) logger.LogInformation("Product: {Reference}", product.ExternalRef);
        foreach (var category in cleanup.Categories) logger.LogInformation("Category: {Name}", category.NameEn);
        foreach (var error in cleanup.ImageCleanupErrors) logger.LogWarning("Image cleanup: {Error}", error);
        return cleanup.ImageCleanupErrors.Count == 0 ? 0 : 1;
    }
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
    var scrapeErrors = 0;
    if (fromCatalog is null)
    {
        var existing = new HashSet<string>(StringComparer.Ordinal);
        if (!fetchOnly)
        {
            var state = await services.GetRequiredService<IImportCatalogQuery>().QueryAsync();
            existing.UnionWith(state.Products.Keys);
        }
        ImmutableList<Merchant> merchants =
        [
            new("Bestsecret", new Uri("https://birmarket.az/merchant/15647-bestsecret")),
            new("TREND", new Uri("https://birmarket.az/merchant/16289-trend"))
        ];
        if (!fetchOnly && await services.GetRequiredService<IBestSecretSingleOrDefaultQuery<bool>>()
            .QueryAsync("SELECT to_regclass('birmarket_stores') IS NOT NULL"))
        {
            merchants = [.. (await services.GetRequiredService<IGetBirMarketStoresQuery>().QueryAsync())
                .Where(store => store.IsEnabled).Select(store => new Merchant(store.Name, new Uri(store.CatalogUrl), store.Id))];
            if (merchants.Count == 0) throw new InvalidOperationException("Enable at least one BirMarket store before importing.");
        }
        if (preferTrend) merchants = [.. merchants.OrderByDescending(merchant => merchant.CatalogUrl.AbsolutePath.StartsWith("/merchant/16289-", StringComparison.Ordinal))];
        var result = await services.GetRequiredService<ICatalogScraper>().FetchAsync(merchants, maxPages, existing, cancellation.Token);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(result.Catalog, options), cancellation.Token);
        await File.WriteAllTextAsync(output + ".scrape-report.json", JsonSerializer.Serialize(new
        {
            result.Listings, result.DuplicateListings, result.ExistingReferences, Products = result.Catalog.Products.Count, result.Issues, result.SelectedListings
        }, options), cancellation.Token);
        scrapeErrors = result.Issues.Count;
        foreach (var issue in result.Issues) logger.LogWarning("Scrape issue: {Issue}", issue);
        logger.LogInformation("Fetched {Listings} listings, {Duplicates} duplicate listings, {Existing} existing references, {Candidates} candidates, {Errors} errors.",
            result.Listings, result.DuplicateListings, result.ExistingReferences, result.Catalog.Products.Count, scrapeErrors);
        logger.LogInformation("Catalog: {Output}", output);
        if (fetchOnly) return scrapeErrors == 0 ? 0 : 1;
    }
    else
    {
        output = fromCatalog;
    }

    // A detail failure excludes that item, but must not prevent importing other verified products.
    var dryRun = !apply;
    var report = await services.GetRequiredService<ICatalogImportCommand>().ExecuteAsync(output, dryRun, cancellation.Token, onlyNew: true);
    var reportPath = await services.GetRequiredService<IImportFile>().WriteReportAsync(output, report, cancellation.Token);
    logger.LogInformation("{Mode}: {Created} new, {Skipped} skipped, {Updated} updated, {Inactive} inactive, {Errors} errors.",
        dryRun ? "Dry run" : "Import", report.Created, report.Skipped, report.Updated, report.Inactive, report.Errors);
    foreach (var item in report.Items.Where(item => item.Messages.Count > 0))
        logger.LogInformation("{Kind} '{Key}' ({Status}): {Messages}", item.Kind, item.Key, item.Status, string.Join(" ", item.Messages));
    logger.LogInformation("Report: {ReportPath}", reportPath);
    if (scrapeErrors > 0) logger.LogWarning("Some products could not be verified and were excluded. See the scrape report and retry.");
    return scrapeErrors == 0 && report.Errors == 0 ? 0 : 1;
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    logger.LogWarning("Cancelled.");
    return 130;
}
catch (Exception exception)
{
    logger.LogError(exception, "Catalog scraper failed.");
    return 1;
}
finally
{
    NLog.LogManager.Shutdown();
}
