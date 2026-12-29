namespace BestSecret.Api.Features.Import.BirMarket;

internal interface IBirMarketVariantIdentity
{
    string Key(string? volume, string? color);
}
