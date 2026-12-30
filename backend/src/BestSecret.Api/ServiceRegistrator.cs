using System.Text.Json;
using System.Text.Json.Serialization;
using BestSecret.Api.DevSeed;
using BestSecret.Api.Features.Seo;
using BestSecret.Api.Features.Import;
using BestSecret.Admins.Implementation;
using BestSecret.Audiences.Implementation;
using BestSecret.Categories.Implementation;
using BestSecret.Common.Implementation;
using BestSecret.Configuration.Implementation;
using BestSecret.Logging.Implementation;
using BestSecret.Products.Implementation;
using BestSecret.Sql.Implementation;
using BestSecret.Storage.Implementation;
using BestSecret.Api.Infrastructure.Errors;
using BestSecret.Api.Infrastructure.Logging;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using NLog;
using NLog.Extensions.Logging;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace BestSecret.Api;

internal static class ServiceRegistrator
{
    public static IServiceCollection AddDevAdminPasswordReset(this IServiceCollection services)
    {
        services.AddBestSecretLogger().AddBestSecretConfiguration(requireJwtSigningKey: false)
            .AddBestSecretSql().AddBestSecretAdmins();
        services.AddSingleton(TimeProvider.System);
        services.AddTransient<IDevAdminPasswordReset, DevAdminPasswordReset>();
        return services;
    }

    public static IServiceCollection AddCatalogImport(this IServiceCollection services)
    {
        services.AddBestSecretLogger().AddBestSecretConfiguration(requireJwtSigningKey: false).AddBestSecretSql().AddBestSecretCommon()
            .AddBestSecretCategories().AddBestSecretAudiences().AddBestSecretProducts().AddBestSecretStorage();
        return services.AddCatalogImportServices();
    }

    public static IServiceCollection AddCatalogImportServices(this IServiceCollection services)
    {
        services.AddTransient<ICatalogImportCommand, CatalogImportCommand>();
        services.AddTransient<IImportFile, ImportFile>();
        services.AddTransient<IImportCatalogQuery, ImportCatalogQuery>();
        services.AddTransient<IImportProductMapper, ImportProductMapper>();
        services.AddTransient<IImportProductIdentity, ImportProductIdentity>();
        services.AddSingleton<IImportImageAddressPolicy, ImportImageAddressPolicy>();
        services.AddTransient<IImportImageVerifier, ImportImageVerifier>();
        services.AddHttpClient<IImportImageDownloader, ImportImageDownloader>()
            .ConfigurePrimaryHttpMessageHandler(provider => new SocketsHttpHandler
            {
                UseProxy = false,
                UseCookies = false,
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectCallback = provider.GetRequiredService<IImportImageAddressPolicy>().ConnectAsync
            });
        return services;
    }

    public static IServiceCollection AddInternalServices(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<BestSecretExceptionHandler>();

        services
            .AddControllers(options =>
                options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider(JsonNamingPolicy.CamelCase)))
            .AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

        services.AddHttpContextAccessor();

        services.AddSingleton<ISitemapBuilder, SitemapBuilder>();

        return services;
    }

    public static IServiceCollection AddScalarService(this IServiceCollection services)
    {
        services.AddOpenApi();

        return services;
    }

    public static ILogger SetupLogging(string logFileName = "api")
    {
        ILogDirectoryResolver resolver = new LogDirectoryResolver();
        var directory = resolver.Resolve(AppContext.BaseDirectory, Directory.GetCurrentDirectory(),
            Environment.GetEnvironmentVariable("BESTSECRET_LOG_DIR"));
        Directory.CreateDirectory(directory);
        LogManager.Setup().LoadConfigurationFromFile(Path.Combine(AppContext.BaseDirectory, "nlog.config"));
        LogManager.Configuration.Variables["logDirectory"] = directory;
        LogManager.Configuration.Variables["logFileName"] = logFileName;
        LogManager.ReconfigExistingLoggers();

        var loggerFactory = new NLogLoggerFactory();

        return loggerFactory.CreateLogger(typeof(Program).ToString());
    }
}
