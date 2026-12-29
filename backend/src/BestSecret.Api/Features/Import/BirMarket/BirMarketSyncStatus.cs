namespace BestSecret.Api.Features.Import.BirMarket;

public sealed record BirMarketSyncStatus(Guid? Id, string State, DateTimeOffset? StartedAt, DateTimeOffset? FinishedAt,
    BirMarketSyncResult? Result, string? Error);
