namespace BestSecret.Api.Features.Import.BirMarket;

public sealed record BirMarketFailedImport(string SourceId, string ProductUrl, string? ProductName, string MerchantName,
    string Stage, string Message, int? HttpStatus, int Attempts, DateTime FirstFailedAt, DateTime LastFailedAt, string[]? ImageUrls = null);
