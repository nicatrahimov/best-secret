using System.Collections.Immutable;
using BestSecret.Api.Features.Admin.Notifications;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketSyncWorker(IServiceScopeFactory scopes, ILogger<BirMarketSyncWorker> logger) : BackgroundService, IBirMarketSyncJobs, IBirMarketSyncProgress
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _queue = new(0, 1);
    private BirMarketSyncStatus _status = new(null, "idle", null, null, null, null);

    public BirMarketSyncStatus Query()
    {
        lock (_gate) return _status;
    }

    public BirMarketSyncStatus Start() => Queue(false);
    public BirMarketSyncStatus StartRetry() => Queue(true);

    public void Report(string stage, int? processed = null, int? total = null)
    {
        lock (_gate)
            if (_status.State == "running") _status = _status with { Stage = stage, Processed = processed, Total = total };
    }

    private BirMarketSyncStatus Queue(bool retryOnly)
    {
        lock (_gate)
        {
            if (_status.State is "queued" or "running") return _status;
            _status = new BirMarketSyncStatus(Guid.CreateVersion7(), "queued", DateTimeOffset.UtcNow, null, null, null) { RetryOnly = retryOnly };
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
            bool retryOnly;
            lock (_gate)
            {
                _status = _status with { State = "running" };
                jobId = _status.Id;
                retryOnly = _status.RetryOnly;
            }
            logger.LogInformation("BirMarket sync {JobId} started.", jobId);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var command = scope.ServiceProvider.GetRequiredService<IBirMarketSyncCommand>();
                var result = await (retryOnly ? command.RetryAsync(stoppingToken) : command.ExecuteAsync(stoppingToken));
                foreach (var issue in result.Issues)
                    logger.LogWarning("BirMarket sync {JobId}: {Issue}", jobId, issue);
                await SaveWarningsAsync(jobId, "warning", result.Issues);
                await SaveNotificationAsync(jobId, result, null);
                logger.LogInformation("BirMarket sync {JobId} completed: {Stores} stores, {Listings} listings, {AddedProducts} new products, {AddedVariants} new variants, {AvailableVariants} available, {UnavailableVariants} unavailable, {Skipped} skipped, absence applied: {AbsenceApplied}, {IssueCount} warnings.",
                    jobId, result.Stores, result.Listings, result.AddedProducts, result.AddedVariants, result.AvailableVariants,
                    result.UnavailableVariants, result.Skipped, result.AbsenceApplied, result.Issues.Count);
                lock (_gate) _status = _status with { State = "completed", FinishedAt = DateTimeOffset.UtcNow, Result = result };
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                const string message = "Sync stopped because the API is shutting down.";
                logger.LogWarning("BirMarket sync {JobId} cancelled because the API is shutting down.", jobId);
                await SaveWarningsAsync(jobId, "error", [message]);
                await SaveNotificationAsync(jobId, null, message);
                lock (_gate) _status = _status with { State = "failed", FinishedAt = DateTimeOffset.UtcNow, Error = message };
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "BirMarket sync {JobId} failed.", jobId);
                var message = exception is InvalidDataException or InvalidOperationException or HttpRequestException
                    ? exception.Message : "BirMarket sync failed. Check the API logs; some earlier changes may have been applied.";
                await SaveWarningsAsync(jobId, "error", [message]);
                await SaveNotificationAsync(jobId, null, message);
                lock (_gate) _status = _status with { State = "failed", FinishedAt = DateTimeOffset.UtcNow, Error = message };
            }
        }
    }

    private async Task SaveWarningsAsync(Guid? jobId, string severity, ImmutableList<string> messages)
    {
        if (jobId is not { } id || messages.Count == 0) return;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISaveBirMarketSyncWarningsCommand>().ExecuteAsync(id, severity, messages);
        }
        catch (Exception exception)
        {
            // The current result must still be readable even if persisting its warning history fails.
            logger.LogError(exception, "Could not save BirMarket warning history for sync {JobId}.", jobId);
        }
    }

    private async Task SaveNotificationAsync(Guid? jobId, BirMarketSyncResult? result, string? error)
    {
        if (jobId is not { } id) return;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISaveAdminNotificationCommand>().ExecuteAsync(id, result, error);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not save the notification for BirMarket sync {JobId}.", jobId);
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        _queue.Dispose();
    }
}
