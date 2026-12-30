using System.Collections.Immutable;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;

namespace BestSecret.Api.Features.Admin.Notifications;

internal sealed class AdminNotificationService(IBestSecretQuery<AdminNotification> query, IBestSecretTransactionFactory transactions)
    : IGetAdminNotificationsQuery, IMarkAdminNotificationsReadCommand, ISaveAdminNotificationCommand
{
    private const string RecentSql = """
        SELECT n.id AS "Id", n.severity AS "Severity", n.message AS "Message", n.added_products AS "AddedProducts",
            n.added_variants AS "AddedVariants", n.available_variants AS "AvailableVariants", n.unavailable_variants AS "UnavailableVariants",
            n.warning_count AS "WarningCount", n.occurred_at AS "OccurredAt", (r.notification_id IS NOT NULL) AS "IsRead"
        FROM admin_notifications n LEFT JOIN admin_notification_reads r ON r.notification_id = n.id AND r.admin_id = @adminId
        ORDER BY n.occurred_at DESC, n.id DESC LIMIT 50
        """;
    private const string ReadSql = """
        INSERT INTO admin_notification_reads (admin_id, notification_id)
        SELECT @adminId, n.id FROM admin_notifications n WHERE n.id = ANY(@ids) ON CONFLICT DO NOTHING
        """;
    private const string InsertSql = """
        INSERT INTO admin_notifications (id, severity, message, added_products, added_variants, available_variants, unavailable_variants, warning_count)
        VALUES (@id, @severity, @message, @addedProducts, @addedVariants, @availableVariants, @unavailableVariants, @warningCount)
        ON CONFLICT (id) DO NOTHING
        """;

    public Task<ImmutableList<AdminNotification>> QueryAsync(Guid adminId) => query.QueryAsync(RecentSql, new { adminId });

    public async Task ExecuteAsync(Guid adminId, ImmutableList<Guid> notificationIds)
    {
        if (notificationIds.Count == 0) return;
        await using var transaction = await transactions.BeginAsync();
        await transaction.ExecuteAsync(ReadSql, new { adminId, ids = notificationIds.Distinct().Take(50).ToArray() });
        await transaction.CommitAsync();
    }

    public async Task ExecuteAsync(Guid jobId, BirMarketSyncResult? result, string? error)
    {
        var warningCount = result?.Issues.Count ?? 0;
        var severity = error is not null ? "error" : warningCount > 0 ? "warning" : "success";
        await using var transaction = await transactions.BeginAsync();
        await transaction.ExecuteAsync(InsertSql, new
        {
            id = jobId, severity, message = error, addedProducts = result?.AddedProducts ?? 0, addedVariants = result?.AddedVariants ?? 0,
            availableVariants = result?.AvailableVariants ?? 0, unavailableVariants = result?.UnavailableVariants ?? 0, warningCount
        });
        await transaction.CommitAsync();
    }
}
