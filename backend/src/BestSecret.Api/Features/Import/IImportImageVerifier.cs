namespace BestSecret.Api.Features.Import;

internal interface IImportImageVerifier
{
    void Verify(Stream stream);
}
