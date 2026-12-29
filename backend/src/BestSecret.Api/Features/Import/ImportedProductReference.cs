namespace BestSecret.Api.Features.Import;

internal sealed record ImportedProductReference(Guid Id, string? ExternalRef, string? ImageUrlsJson,
    string Brand = "", string NameAz = "", string NameEn = "");
