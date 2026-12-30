using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Api.Features.Admin.Notifications;
using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace BestSecret.Api.Tests.Import;

public sealed class BirMarketSyncWorkerTests
{
    [Fact]
    public void Concurrent_requests_reuse_the_queued_job()
    {
        using var worker = new BirMarketSyncWorker(Substitute.For<IServiceScopeFactory>(), Substitute.For<ILogger<BirMarketSyncWorker>>());
        Assert.Equal("idle", worker.Query().State);
        var first = worker.Start();
        var second = worker.Start();
        Assert.Equal("queued", first.State);
        Assert.Equal(first.Id, second.Id);
        Assert.NotNull(second.Id);
    }

    [Theory]
    [InlineData(false, "warning", "Image download failed")]
    [InlineData(true, "error", "Catalog scan failed")]
    public async Task Completed_and_failed_jobs_persist_their_warnings(bool fail, string severity, string message)
    {
        var command = Substitute.For<IBirMarketSyncCommand>();
        if (fail)
            command.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromException<BirMarketSyncResult>(new InvalidDataException(message)));
        else
            command.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(new BirMarketSyncResult(1, 1, 0, 0, 0, 0, 0, true, [message]));

        var saved = new TaskCompletionSource<(Guid JobId, string Severity, ImmutableList<string> Messages)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var warnings = Substitute.For<ISaveBirMarketSyncWarningsCommand>();
        warnings.ExecuteAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<ImmutableList<string>>())
            .Returns(call =>
            {
                saved.TrySetResult((call.ArgAt<Guid>(0), call.ArgAt<string>(1), call.ArgAt<ImmutableList<string>>(2)));
                return Task.CompletedTask;
            });
        var notifications = Substitute.For<ISaveAdminNotificationCommand>();
        using var provider = new ServiceCollection().AddSingleton(command).AddSingleton(warnings).AddSingleton(notifications).BuildServiceProvider();
        using var worker = new BirMarketSyncWorker(provider.GetRequiredService<IServiceScopeFactory>(), Substitute.For<ILogger<BirMarketSyncWorker>>());
        await worker.StartAsync(TestContext.Current.CancellationToken);
        var job = worker.Start();
        var warning = await saved.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await worker.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(job.Id, warning.JobId);
        Assert.Equal(severity, warning.Severity);
        Assert.Equal([message], warning.Messages);
        Assert.Equal(fail ? "failed" : "completed", worker.Query().State);
        await notifications.Received(1).ExecuteAsync(job.Id!.Value,
            Arg.Is<BirMarketSyncResult?>(result => fail ? result == null : result != null && result.Issues.Contains(message)),
            fail ? message : null);
    }
}
