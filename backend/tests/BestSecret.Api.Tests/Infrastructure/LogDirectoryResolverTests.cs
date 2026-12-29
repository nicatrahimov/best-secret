using BestSecret.Api.Infrastructure.Logging;

namespace BestSecret.Api.Tests.Infrastructure;

public sealed class LogDirectoryResolverTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"bestsecret-logs-{Guid.NewGuid():N}");
    private readonly LogDirectoryResolver _resolver = new();

    public LogDirectoryResolverTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "repository", "backend"));
        Directory.CreateDirectory(Path.Combine(_root, "repository", "frontend"));
        File.WriteAllText(Path.Combine(_root, "repository", "backend", "BestSecret.slnx"), "");
        File.WriteAllText(Path.Combine(_root, "repository", "frontend", "package.json"), "{}");
        Directory.CreateDirectory(Path.Combine(_root, "repository", "backend", "bin"));
    }

    [Fact]
    public void Development_logs_use_repository_root_regardless_of_working_directory()
    {
        var repository = Path.Combine(_root, "repository");
        var application = Path.Combine(repository, "backend", "bin");
        Assert.Equal(Path.Combine(repository, "logs"), _resolver.Resolve(application, _root, null));
        Assert.Equal(Path.Combine(repository, "logs"), _resolver.Resolve(application, repository, " "));
    }

    [Fact]
    public void Published_application_can_use_repository_when_started_from_it()
    {
        var repository = Path.Combine(_root, "repository");
        Assert.Equal(Path.Combine(repository, "logs"), _resolver.Resolve(Path.GetPathRoot(_root)!, repository, null));
    }

    [Fact]
    public void Standalone_application_defaults_to_its_own_directory()
    {
        var application = Path.GetPathRoot(_root)!;
        Assert.Equal(Path.Combine(application, "logs"), _resolver.Resolve(application, application, null));
    }

    [Fact]
    public void Absolute_override_is_preserved_and_relative_override_uses_repository_root()
    {
        var repository = Path.Combine(_root, "repository");
        var application = Path.Combine(repository, "backend", "bin");
        var custom = Path.Combine(_root, "custom");
        Assert.Equal(custom, _resolver.Resolve(application, _root, custom));
        Assert.Equal(Path.Combine(repository, "custom"), _resolver.Resolve(application, _root, "custom"));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
