namespace BestSecret.Api.Features.Admin.Notifications;

internal static class DependencyInjection
{
    public static IServiceCollection AddAdminNotifications(this IServiceCollection services)
    {
        services.AddTransient<AdminNotificationService>();
        services.AddTransient<IGetAdminNotificationsQuery>(provider => provider.GetRequiredService<AdminNotificationService>());
        services.AddTransient<IMarkAdminNotificationsReadCommand>(provider => provider.GetRequiredService<AdminNotificationService>());
        services.AddTransient<ISaveAdminNotificationCommand>(provider => provider.GetRequiredService<AdminNotificationService>());
        return services;
    }
}
