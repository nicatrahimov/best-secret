namespace BestSecret.Api.Infrastructure.Logging;

internal sealed class LogDirectoryResolver : ILogDirectoryResolver
{
    public string Resolve(string applicationDirectory, string workingDirectory, string? configuredDirectory)
    {
        var root = FindRepositoryRoot(applicationDirectory) ?? FindRepositoryRoot(workingDirectory)
            ?? Path.GetFullPath(applicationDirectory);
        return Path.GetFullPath(string.IsNullOrWhiteSpace(configuredDirectory) ? "logs" : configuredDirectory, root);
    }

    private string? FindRepositoryRoot(string directory)
    {
        for (var candidate = new DirectoryInfo(directory); candidate is not null; candidate = candidate.Parent)
        {
            if (File.Exists(Path.Combine(candidate.FullName, "backend", "BestSecret.slnx")) &&
                File.Exists(Path.Combine(candidate.FullName, "frontend", "package.json")))
            {
                return candidate.FullName;
            }
        }
        return null;
    }
}
