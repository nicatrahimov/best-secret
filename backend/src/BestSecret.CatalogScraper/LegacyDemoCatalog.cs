using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;

namespace BestSecret.CatalogScraper;

// Historical identity markers solely for removing old demo records; never used to seed a catalog.
internal sealed class LegacyDemoCatalog
{
    internal static readonly ImmutableList<CategoryEntry> Categories =
    [
        new("perfumes", null, "Ətirlər", "Perfumes"),
        new("cosmetics", null, "Kosmetika", "Cosmetics"),
        new("skincare", null, "Dəriyə qulluq", "Skincare"),
        new("makeup", null, "Makiyaj", "Makeup"),
        new("makeup-lips", "makeup", "Dodaqlar", "Lips"),
        new("makeup-face", "makeup", "Üz", "Face"),
        new("body-care", null, "Bədənə qulluq", "Body Care"),
        new("hair-care", null, "Saça qulluq", "Hair Care"),
        new("gift-sets", null, "Hədiyyə dəstləri", "Gift Sets"),
        new("accessories", null, "Aksesuarlar", "Accessories"),
    ];

    internal static readonly ImmutableList<string> References = ["poc:p01", "poc:p02", "poc:p03", "poc:p04", "poc:p05", "poc:p06", "poc:p07", "poc:p08", "poc:p09", "poc:p10", "poc:p11", "poc:p12", "poc:p13", "poc:p14", "poc:p15", "poc:p16", "poc:p17", "poc:p18", "poc:p19", "poc:p20", "poc:p21", "poc:p22", "poc:p23", "poc:p24", "poc:p25"];
}
