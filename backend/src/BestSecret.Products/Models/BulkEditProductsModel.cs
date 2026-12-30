using System.Collections.Immutable;

namespace BestSecret.Products.Models;

public sealed record BulkEditProductsModel(ImmutableList<Guid> ProductIds, bool? IsActive, Guid? CategoryId, Guid? AudienceId,
    bool ReplaceCategories, bool ReplaceAudiences);
