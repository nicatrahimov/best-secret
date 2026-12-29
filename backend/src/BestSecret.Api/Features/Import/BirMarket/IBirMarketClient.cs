namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IBirMarketClient
{
    Task<string> GetAsync(Uri url, CancellationToken cancellationToken);
}
