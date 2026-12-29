namespace BestSecret.Api.Features.Import.Entries;

internal sealed record VariantEntry(
    string? Volume, string? ColorAz, string? ColorEn, string? ColorCode, string? ColorHex,
    decimal Price, decimal? SalePrice, bool InStock, bool IsDefault);
