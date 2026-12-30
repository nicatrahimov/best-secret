namespace BestSecret.Api.Features.Import.BirMarket;

public sealed record BirMarketSyncStatus(Guid? Id, string State, DateTimeOffset? StartedAt, DateTimeOffset? FinishedAt,
    BirMarketSyncResult? Result, string? Error)
{
    public string? Stage { get; init; }
    public bool RetryOnly { get; init; }
    public int? Processed { get; init; }
    public int? Total { get; init; }
}
