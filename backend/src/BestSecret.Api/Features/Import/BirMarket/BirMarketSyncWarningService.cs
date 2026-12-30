using System.Collections.Immutable;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketSyncWarningService(IBestSecretQuery<BirMarketSyncWarning> query, IBestSecretTransactionFactory transactions)
    : IGetBirMarketSyncWarningsQuery, ISaveBirMarketSyncWarningsCommand
{
    private const string RecentSql = """
        SELECT id AS "Id", job_id AS "JobId", severity AS "Severity", message AS "Message", occurred_at AS "OccurredAt"
        FROM birmarket_sync_warnings ORDER BY occurred_at DESC, id DESC LIMIT 50
        """;
    private const string InsertSql = """
        INSERT INTO birmarket_sync_warnings (id, job_id, severity, message)
        SELECT entry.id, @jobId, @severity, entry.message FROM unnest(@ids, @messages) AS entry(id, message)
        """;

    public Task<ImmutableList<BirMarketSyncWarning>> QueryAsync() => query.QueryAsync(RecentSql);

    public async Task ExecuteAsync(Guid jobId, string severity, ImmutableList<string> messages)
    {
        if (messages.Count == 0) return;
        var ids = messages.Select(_ => Guid.CreateVersion7()).ToArray();
        await using var transaction = await transactions.BeginAsync();
        await transaction.ExecuteAsync(InsertSql, new { ids, jobId, severity, messages = messages.ToArray() });
        await transaction.CommitAsync();
    }
}
