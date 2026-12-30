using System.Collections.Immutable;

namespace BestSecret.Api.Features.Admin.Notifications;

public interface IGetAdminNotificationsQuery
{
    Task<ImmutableList<AdminNotification>> QueryAsync(Guid adminId);
}
