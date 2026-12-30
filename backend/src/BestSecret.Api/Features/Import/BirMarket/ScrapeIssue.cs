namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record ScrapeIssue(string Source, string Message)
{
    public string? SourceId { get; init; }
    public string? MerchantName { get; init; }
    public int? HttpStatus { get; init; }
}
