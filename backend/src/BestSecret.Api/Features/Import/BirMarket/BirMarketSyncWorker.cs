namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketSyncWorker(IServiceScopeFactory scopes, ILogger<BirMarketSyncWorker> logger) : BackgroundService, IBirMarketSyncJobs
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _queue = new(0, 1);
    private BirMarketSyncStatus _status = new(null, "idle", null, null, null, null);

    public BirMarketSyncStatus Query()
    {
        lock (_gate) return _status;
    }

    public BirMarketSyncStatus Start()
    {
        lock (_gate)
        {
            if (_status.State is "queued" or "running") return _status;
            _status = new BirMarketSyncStatus(Guid.CreateVersion7(), "queued", DateTimeOffset.UtcNow, null, null, null);
            _queue.Release();
            return _status;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await _queue.WaitAsync(stoppingToken);
            Guid? jobId;
            lock (_gate)
            {
                _status = _status with { State = "running" };
                jobId = _status.Id;
            }
            logger.LogInformation("BirMarket sync {JobId} started.", jobId);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<IBirMarketSyncCommand>().ExecuteAsync(stoppingToken);
                foreach (var issue in result.Issues)
                    logger.LogWarning("BirMarket sync {JobId}: {Issue}", jobId, issue);
                logger.LogInformation("BirMarket sync {JobId} completed: {Stores} stores, {Listings} listings, {AddedProducts} new products, {AddedVariants} new variants, {AvailableVariants} available, {UnavailableVariants} unavailable, {Skipped} skipped, absence applied: {AbsenceApplied}, {IssueCount} warnings.",
                    jobId, result.Stores, result.Listings, result.AddedProducts, result.AddedVariants, result.AvailableVariants,
                    result.UnavailableVariants, result.Skipped, result.AbsenceApplied, result.Issues.Count);
                lock (_gate) _status = _status with { State = "completed", FinishedAt = DateTimeOffset.UtcNow, Result = result };
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("BirMarket sync {JobId} cancelled because the API is shutting down.", jobId);
                lock (_gate) _status = _status with { State = "failed", FinishedAt = DateTimeOffset.UtcNow, Error = "Sync stopped because the API is shutting down." };
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "BirMarket sync {JobId} failed.", jobId);
                var message = exception is InvalidDataException or InvalidOperationException or HttpRequestException
                    ? exception.Message : "BirMarket sync failed. Check the API logs; some earlier changes may have been applied.";
                lock (_gate) _status = _status with { State = "failed", FinishedAt = DateTimeOffset.UtcNow, Error = message };
            }
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        _queue.Dispose();
    }
}
