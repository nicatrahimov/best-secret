using System.Collections.Immutable;
using BestSecret.Products.Models;

namespace BestSecret.Api.Features.Admin.Products.Requests;

public sealed record BulkEditProductsRequest
{
    public ImmutableList<Guid> ProductIds { get; init; } = [];
    public bool? IsActive { get; init; }
    public Guid? CategoryId { get; init; }
    public Guid? AudienceId { get; init; }
    public bool ReplaceCategories { get; init; }
    public bool ReplaceAudiences { get; init; }

    public BulkEditProductsModel ToModel() => new(ProductIds, IsActive, CategoryId, AudienceId, ReplaceCategories, ReplaceAudiences);
}
