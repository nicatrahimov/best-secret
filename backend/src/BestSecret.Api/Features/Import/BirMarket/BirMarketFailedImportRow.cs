namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record BirMarketFailedImportRow(string SourceId, string ProductUrl, string? ProductName, string MerchantName,
    string Stage, string Message, int? HttpStatus, int Attempts, DateTime FirstFailedAt, DateTime LastFailedAt, string? ImageUrlsJson);
