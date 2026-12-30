using BestSecret.Api.Features.Import.BirMarket;

namespace BestSecret.Api.Features.Admin.Notifications;

internal interface ISaveAdminNotificationCommand
{
    Task ExecuteAsync(Guid jobId, BirMarketSyncResult? result, string? error);
}
