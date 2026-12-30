using BestSecret.Common.Exceptions;

namespace BestSecret.Orders.Exceptions;

/// <summary>The cart no longer matches what the shopper saw, or its key belongs to another order.</summary>
public sealed class OrderConflictException(string message) : ConflictException(message, new Dictionary<string, object?>());
