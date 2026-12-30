using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

public sealed record BirMarketImportFailure(string SourceId, string ProductUrl, string? ProductName, string MerchantName,
    string Stage, string Message, int? HttpStatus)
{
    public ImmutableList<string> ImageUrls { get; init; } = [];
}
