using System.ComponentModel.DataAnnotations;

namespace BestSecret.Api.Features.Import.BirMarket;

public sealed record SaveBirMarketStoreRequest([property: Required, MaxLength(100)] string Name,
    [property: Required, MaxLength(500)] string CatalogUrl);
