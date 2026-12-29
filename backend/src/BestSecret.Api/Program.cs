using BestSecret.Api;
using BestSecret.Api.DevSeed;
using BestSecret.Api.Features.Import;
using DotNetEnv;
using DotNetEnv.Configuration;
using NLog;
using NLog.Extensions.Logging;
using NLog.Web;

var logger = ServiceRegistrator.SetupLogging(args.FirstOrDefault() switch
{
    "import" => "import",
    "reset-dev-admin-password" => "admin-maintenance",
    _ => "api"
});

try
{
    if (args.FirstOrDefault() == "reset-dev-admin-password")
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: reset-dev-admin-password (reads ADMIN__PASSWORD from configuration)");
            Environment.ExitCode = 2;
            return;
        }

        var resetBuilder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
        });
        resetBuilder.Logging.ClearProviders().AddNLog();
        if (!resetBuilder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException("Password reset is available only in Development.");
        }

        resetBuilder.Configuration.AddDotNetEnv(".env", LoadOptions.TraversePath()).AddEnvironmentVariables();
        resetBuilder.Services.AddDevAdminPasswordReset();
        using var resetHost = resetBuilder.Build();
        await using var resetScope = resetHost.Services.CreateAsyncScope();
        var username = await resetScope.ServiceProvider.GetRequiredService<IDevAdminPasswordReset>().ExecuteAsync();
        logger.LogInformation("Password reset for '{Username}'. Sign in with the configured ADMIN__PASSWORD.", username);
        return;
    }

    if (args.FirstOrDefault() == "import")
    {
        if (args.Length is < 2 or > 3 || args[1].StartsWith('-') || (args.Length == 3 && args[2] != "--dry-run"))
        {
            Console.Error.WriteLine("Usage: import <catalog.json> [--dry-run]");
            Environment.ExitCode = 2;
            return;
        }

        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += cancel;
        try
        {
            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                ContentRootPath = AppContext.BaseDirectory,
                EnvironmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                    ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            });
            builder.Logging.ClearProviders().AddNLog();
            if (builder.Environment.IsDevelopment())
            {
                builder.Configuration.AddDotNetEnv(".env", LoadOptions.TraversePath()).AddEnvironmentVariables();
            }
            builder.Services.AddCatalogImport();
            using var importHost = builder.Build();
            await using var scope = importHost.Services.CreateAsyncScope();
            var path = Path.GetFullPath(args[1]);
            var dryRun = args.Length == 3;
            var report = await scope.ServiceProvider.GetRequiredService<ICatalogImportCommand>().ExecuteAsync(path, dryRun, cancellation.Token);

            logger.LogInformation("{Mode}: {Created} new, {Updated} updated, {Inactive} inactive, {Errors} errors.",
                dryRun ? "Dry run" : "Import", report.Created, report.Updated, report.Inactive, report.Errors);
            foreach (var item in report.Items.Where(item => item.Messages.Count > 0))
            {
                logger.LogInformation("{Kind} '{Key}' ({Status}): {Messages}", item.Kind, item.Key, item.Status, string.Join(" ", item.Messages));
            }
            if (!dryRun)
            {
                var reportPath = await scope.ServiceProvider.GetRequiredService<IImportFile>().WriteReportAsync(path, report, cancellation.Token);
                logger.LogInformation("Report: {ReportPath}", reportPath);
            }
            Environment.ExitCode = report.Errors == 0 ? 0 : 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancel;
        }
        return;
    }

    logger.LogInformation("Starting up");

    var host = Host.CreateDefaultBuilder(args)
        .ConfigureAppConfiguration((context, configuration) =>
        {
            if (context.HostingEnvironment.IsDevelopment())
            {
                configuration.AddDotNetEnv(".env", LoadOptions.TraversePath()).AddEnvironmentVariables().AddCommandLine(args);
            }
        })
        .ConfigureLogging(logging => logging.ClearProviders())
        .UseNLog()
        .ConfigureWebHostDefaults(webBuilder => webBuilder.UseStartup<Startup>())
        .Build();

    await host.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    logger.LogCritical(ex, args.FirstOrDefault() switch
    {
        "import" => "Catalog import failed.",
        "reset-dev-admin-password" => "Development admin password reset failed.",
        _ => "Application start-up failed."
    });
    Environment.ExitCode = 1;
}
finally
{
    LogManager.Shutdown();
}

public partial class Program;
