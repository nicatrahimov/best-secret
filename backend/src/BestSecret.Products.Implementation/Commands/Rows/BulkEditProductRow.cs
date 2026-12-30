namespace BestSecret.Products.Implementation.Commands.Rows;

internal sealed record BulkEditProductRow(Guid Id, string NameAz, string NameEn, bool IsActive, int CategoryCount, int AudienceCount, bool HasDefaultVariant);
