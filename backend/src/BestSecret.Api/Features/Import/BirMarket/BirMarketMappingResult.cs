using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed record BirMarketMappingResult(Dictionary<string, Guid> Mapped, int AddedVariants, int Skipped, ImmutableList<string> Issues);
