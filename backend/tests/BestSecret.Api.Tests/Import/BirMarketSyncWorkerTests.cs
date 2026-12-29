using BestSecret.Api.Features.Import.BirMarket;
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
}
