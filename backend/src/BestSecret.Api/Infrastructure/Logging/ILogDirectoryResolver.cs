namespace BestSecret.Api.Infrastructure.Logging;

internal interface ILogDirectoryResolver
{
    string Resolve(string applicationDirectory, string workingDirectory, string? configuredDirectory);
}
