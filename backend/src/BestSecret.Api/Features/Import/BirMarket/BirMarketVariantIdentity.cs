namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketVariantIdentity : IBirMarketVariantIdentity
{
    public string Key(string? volume, string? color) => $"{(volume ?? string.Empty).Replace(" ", "", StringComparison.Ordinal).Replace("мл", "ml", StringComparison.OrdinalIgnoreCase).Replace(',', '.').ToLowerInvariant()}|{color?.Trim().ToLowerInvariant()}";
}
