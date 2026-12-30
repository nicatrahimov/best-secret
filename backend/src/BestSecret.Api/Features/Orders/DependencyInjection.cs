using System.Threading.RateLimiting;
using BestSecret.Api.Features.Orders.Telegram;
using BestSecret.Configuration;
using Microsoft.AspNetCore.RateLimiting;

namespace BestSecret.Api.Features.Orders;

internal static class DependencyInjection
{
    public static IServiceCollection AddOrders(this IServiceCollection services)
    {
        services
            .AddOptions<RateLimiterOptions>()
            .Configure<IBestSecretConfiguration>((options, configuration) =>
                options.AddPolicy(OrdersController.RateLimitPolicy, httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = configuration.Global.Orders.RequestsPerMinute,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        })));

        services.AddSingleton<IOrderAlertSignal, OrderAlertSignal>();
        services.AddSingleton<ITelegramOrderFormatter, TelegramOrderFormatter>();
        services.AddSingleton<ITelegramRetryPolicy, TelegramRetryPolicy>();
        services.AddTransient<IOrderAlertSender, OrderAlertSender>();
        // The request address contains the bot token, so the default request logging must stay off.
        services.AddHttpClient<ITelegramClient, TelegramClient>(client => client.Timeout = TimeSpan.FromSeconds(15))
            .RemoveAllLoggers();
        services.AddHostedService<OrderAlertWorker>();

        return services;
    }
}
