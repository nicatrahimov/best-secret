namespace BestSecret.CatalogScraper;

internal sealed record DemoCategoryRow(Guid Id, Guid? ParentId, string NameAz, string NameEn, int SortOrder);
