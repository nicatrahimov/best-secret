using BestSecret.Configuration;

namespace BestSecret.Api.Features.Orders.Telegram;

internal sealed class OrderAlertWorker(
    IServiceScopeFactory scopes,
    IOrderAlertSignal signal,
    IBestSecretConfiguration configuration,
    ILogger<OrderAlertWorker> logger) : BackgroundService
{
    private readonly TimeSpan _interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.Global.Telegram.IsConfigured)
        {
            logger.LogInformation("Telegram order alerts are off: the bot token or chat id is not set.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IOrderAlertSender>().SendDueAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Sending order alerts failed.");
            }

            await signal.WaitAsync(_interval, stoppingToken);
        }
    }
}
