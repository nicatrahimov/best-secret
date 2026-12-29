using BestSecret.Common.Exceptions;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketStoreValidationException(IReadOnlyDictionary<string, string[]> errors)
    : ValidationFailedException(errors, "Invalid BirMarket store.");
