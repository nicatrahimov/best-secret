using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record ProductDetails(string Name, string Brand, string? Description, ImmutableList<string> Images,
    string? Category = null, string? Audience = null, string? Color = null, string? ColorCode = null);
