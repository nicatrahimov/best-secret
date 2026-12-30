using BestSecret.Common.Exceptions;

namespace BestSecret.Orders.Exceptions;

public sealed class OrderValidationException(IReadOnlyDictionary<string, string[]> errors)
    : ValidationFailedException(errors, "Order validation failed.");
