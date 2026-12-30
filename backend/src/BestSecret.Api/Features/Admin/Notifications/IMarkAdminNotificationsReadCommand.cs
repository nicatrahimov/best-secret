using System.Collections.Immutable;

namespace BestSecret.Api.Features.Admin.Notifications;

public interface IMarkAdminNotificationsReadCommand
{
    Task ExecuteAsync(Guid adminId, ImmutableList<Guid> notificationIds);
}
