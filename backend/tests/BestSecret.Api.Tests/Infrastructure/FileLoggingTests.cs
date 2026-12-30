using NLog;
using NLog.Targets;

namespace BestSecret.Api.Tests.Infrastructure;

public sealed class FileLoggingTests
{
    [Fact]
    public void File_target_rotates_and_limits_archive_count()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"bestsecret-archive-log-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            using var factory = new LogFactory();
            factory.Setup().LoadConfigurationFromFile(Path.Combine(AppContext.BaseDirectory, "nlog.config"));
            factory.Configuration.Variables["logDirectory"] = directory;
            factory.Configuration.Variables["logFileName"] = "test";
            var target = Assert.Single(factory.Configuration.AllTargets.OfType<FileTarget>(), target => target.Name is "file" or "file_wrapped");
            target.ArchiveAboveSize = 64;
            target.MaxArchiveFiles = 2;
            factory.ReconfigExistingLoggers();
            var logger = factory.GetLogger("BestSecret.Test");
            for (var index = 0; index < 6; index++)
            {
                logger.Info($"Log entry {index}: {new string('x', 100)}");
                factory.Flush();
            }
            factory.Shutdown();

            Assert.Contains("Log entry 5", File.ReadAllText(Path.Combine(directory, "test.log")));
            Assert.Equal(2, Directory.GetFiles(Path.Combine(directory, "archive"), "test.*.log").Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void BirMarket_failure_is_written_to_both_dedicated_logs_with_the_product_link()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"bestsecret-birmarket-log-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            using var factory = new LogFactory();
            factory.Setup().LoadConfigurationFromFile(Path.Combine(AppContext.BaseDirectory, "nlog.config"));
            factory.Configuration.Variables["logDirectory"] = directory;
            factory.Configuration.Variables["logFileName"] = "test";
            factory.ReconfigExistingLoggers();
            factory.GetLogger("BestSecret.Api.Features.Import.BirMarket.BirMarketSyncWorker").Info("Sync started");
            const string url = "https://birmarket.az/product/123-fixture";
            factory.GetLogger("BestSecret.Api.Features.Import.BirMarket.BirMarketImportFailures").Warn($"Image failed: {url}");
            factory.Flush();
            factory.Shutdown();
            Assert.Contains(url, File.ReadAllText(Path.Combine(directory, "birmarket-failed.log")));
            var sync = File.ReadAllText(Path.Combine(directory, "birmarket-sync.log"));
            Assert.Contains("Sync started", sync);
            Assert.Contains(url, sync);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Configured_file_target_persists_messages_and_exceptions()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"bestsecret-file-log-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            using var factory = new LogFactory();
            factory.Setup().LoadConfigurationFromFile(Path.Combine(AppContext.BaseDirectory, "nlog.config"));
            factory.Configuration.Variables["logDirectory"] = directory;
            factory.Configuration.Variables["logFileName"] = "test";
            factory.ReconfigExistingLoggers();
            var logger = factory.GetLogger("BestSecret.Test");
            logger.Info("Sync started");
            logger.Error(new InvalidOperationException("Image download failed"), "Sync error");
            factory.Flush();
            factory.Shutdown();

            var contents = File.ReadAllText(Path.Combine(directory, "test.log"));
            Assert.Contains("INFO | BestSecret.Test | Sync started", contents);
            Assert.Contains("ERROR | BestSecret.Test | Sync error", contents);
            Assert.Contains("Image download failed", contents);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
