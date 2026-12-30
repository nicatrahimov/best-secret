using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import;

internal sealed record ImportItemResult(string Kind, string Key, string Status, bool Inactive, ImmutableList<string> Messages)
{
    public string? FailureStage { get; init; }
    public int? HttpStatus { get; init; }
    public ImmutableList<string> FailedImageUrls { get; init; } = [];
}
