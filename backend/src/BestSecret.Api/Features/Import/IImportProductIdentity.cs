using System.Collections.Immutable;

namespace BestSecret.Api.Features.Import;

internal interface IImportProductIdentity
{
    ImmutableList<string> Keys(string brand, string nameAz, string nameEn);
}
