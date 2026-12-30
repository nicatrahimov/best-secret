using BestSecret.Orders.Commands;
using BestSecret.Orders.Implementation.Commands;
using BestSecret.Orders.Implementation.Queries;
using BestSecret.Orders.Implementation.Validators;
using BestSecret.Orders.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace BestSecret.Orders.Implementation;

public static class DependencyInjection
{
    public static IServiceCollection AddBestSecretOrders(this IServiceCollection services)
    {
        services.AddTransient<ICreateOrderCommand, CreateOrderCommand>();
        services.AddTransient<ISetOrderStatusCommand, SetOrderStatusCommand>();
        services.AddTransient<IRecordOrderAlertCommand, RecordOrderAlertCommand>();
        services.AddTransient<IGetOrderPageQuery, GetOrderPageQuery>();
        services.AddTransient<IGetOrderQuery, GetOrderQuery>();
        services.AddTransient<IGetNewOrderCountQuery, GetNewOrderCountQuery>();
        services.AddTransient<IGetDueOrderAlertsQuery, GetDueOrderAlertsQuery>();
        services.AddSingleton<IPhoneNormalizer, PhoneNormalizer>();
        services.AddSingleton<IOrderValidator, OrderValidator>();

        return services;
    }
}
