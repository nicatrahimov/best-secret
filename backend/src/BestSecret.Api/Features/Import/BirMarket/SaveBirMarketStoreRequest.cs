using System.ComponentModel.DataAnnotations;

namespace BestSecret.Api.Features.Import.BirMarket;

public sealed record SaveBirMarketStoreRequest([Required, MaxLength(100)] string Name,
    [Required, MaxLength(500)] string CatalogUrl);
