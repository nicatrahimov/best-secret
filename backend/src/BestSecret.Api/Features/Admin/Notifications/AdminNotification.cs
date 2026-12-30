namespace BestSecret.Api.Features.Admin.Notifications;

public sealed record AdminNotification(Guid Id, string Severity, string? Message, int AddedProducts, int AddedVariants,
    int AvailableVariants, int UnavailableVariants, int WarningCount, DateTime OccurredAt, bool IsRead);
