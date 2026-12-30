using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BestSecret.Api.Features.Import.BirMarket;

internal static class DependencyInjection
{
    public static IServiceCollection AddBirMarketScraper(this IServiceCollection services)
    {
        services.AddTransient<ICatalogScraper, CatalogScraper>();
        services.AddTransient<IBirMarketParser, BirMarketParser>();
        services.AddTransient<IProductEntryMapper, ProductEntryMapper>();
        services.AddTransient<IProductBatchMerger, ProductBatchMerger>();
        services.TryAddTransient<IImportProductIdentity, ImportProductIdentity>();
        services.AddHttpClient<IBirMarketClient, BirMarketClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.MaxResponseContentBufferSize = 16 * 1024 * 1024;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("BestSecretCatalogImporter/1.0");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("az");
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        return services;
    }

    public static IServiceCollection AddBirMarketStoreServices(this IServiceCollection services)
    {
        services.AddTransient<BirMarketStoreService>();
        services.AddTransient<IGetBirMarketStoresQuery>(provider => provider.GetRequiredService<BirMarketStoreService>());
        services.AddTransient<ISaveBirMarketStoreCommand>(provider => provider.GetRequiredService<BirMarketStoreService>());
        services.AddTransient<ISetBirMarketStoreEnabledCommand>(provider => provider.GetRequiredService<BirMarketStoreService>());
        services.AddTransient<ISetBirMarketStorePriorityCommand>(provider => provider.GetRequiredService<BirMarketStoreService>());
        return services;
    }

    public static IServiceCollection AddBirMarketSync(this IServiceCollection services)
    {
        services.AddBirMarketStoreServices();
        services.AddTransient<IBirMarketSourceLinks, BirMarketSourceLinks>();
        services.AddTransient<IBirMarketVariantMapper, BirMarketVariantMapper>();
        services.AddTransient<IBirMarketVariantAppender, BirMarketVariantAppender>();
        services.AddTransient<IBirMarketVariantIdentity, BirMarketVariantIdentity>();
        services.AddTransient<IBirMarketSyncCommand, BirMarketSyncCommand>();
        services.AddTransient<IBirMarketImportFailures, BirMarketImportFailures>();
        services.AddTransient<BirMarketSyncWarningService>();
        services.AddTransient<IGetBirMarketSyncWarningsQuery>(provider => provider.GetRequiredService<BirMarketSyncWarningService>());
        services.AddTransient<ISaveBirMarketSyncWarningsCommand>(provider => provider.GetRequiredService<BirMarketSyncWarningService>());
        services.AddSingleton<BirMarketSyncWorker>();
        services.AddSingleton<IBirMarketSyncJobs>(provider => provider.GetRequiredService<BirMarketSyncWorker>());
        services.AddSingleton<IBirMarketSyncProgress>(provider => provider.GetRequiredService<BirMarketSyncWorker>());
        services.AddHostedService(provider => provider.GetRequiredService<BirMarketSyncWorker>());
        return services;
    }
}
