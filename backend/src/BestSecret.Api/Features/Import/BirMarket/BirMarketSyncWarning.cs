namespace BestSecret.Api.Features.Import.BirMarket;

public sealed record BirMarketSyncWarning(Guid Id, Guid JobId, string Severity, string Message, DateTime OccurredAt);
