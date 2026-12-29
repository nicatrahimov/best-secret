using BestSecret.Admins.Commands;
using BestSecret.Admins.Models;
using BestSecret.Admins.Queries;
using BestSecret.Api.DevSeed;
using BestSecret.Configuration;
using BestSecret.Configuration.Global;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace BestSecret.Api.Tests.DevSeed;

public sealed class DevAdminPasswordResetTests
{
    private readonly IHostEnvironment _environment = Substitute.For<IHostEnvironment>();
    private readonly IBestSecretConfiguration _configuration = Substitute.For<IBestSecretConfiguration>();
    private readonly IGetAdminUsersQuery _users = Substitute.For<IGetAdminUsersQuery>();
    private readonly ISetAdminPasswordCommand _setPassword = Substitute.For<ISetAdminPasswordCommand>();
    private readonly Guid _id = Guid.CreateVersion7();

    public DevAdminPasswordResetTests()
    {
        _environment.EnvironmentName.Returns(Environments.Development);
        Configure("Host=localhost;Port=5433;Database=bestsecret");
        _users.QueryAsync().Returns([new AdminUserModel(_id, "admin", default, null)]);
    }

    [Fact]
    public async Task Uses_configured_password_for_existing_local_admin()
    {
        Assert.Equal("admin", await CreateCommand().ExecuteAsync());
        await _setPassword.Received(1).ExecuteAsync(_id, "test-password");
    }

    [Theory]
    [InlineData("Host=remote.example;Port=5433;Database=bestsecret")]
    [InlineData("Host=localhost;Port=5432;Database=bestsecret")]
    [InlineData("Host=localhost;Port=5433;Database=other")]
    public async Task Rejects_other_databases(string connectionString)
    {
        Configure(connectionString);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateCommand().ExecuteAsync());
        await _users.DidNotReceive().QueryAsync();
    }

    [Fact]
    public async Task Rejects_production()
    {
        _environment.EnvironmentName.Returns(Environments.Production);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateCommand().ExecuteAsync());
        await _users.DidNotReceive().QueryAsync();
    }

    [Fact]
    public async Task Does_not_create_or_reset_another_user()
    {
        _users.QueryAsync().Returns([new AdminUserModel(_id, "other", default, null)]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateCommand().ExecuteAsync());
        await _setPassword.DidNotReceive().ExecuteAsync(Arg.Any<Guid>(), Arg.Any<string>());
    }

    private DevAdminPasswordReset CreateCommand() => new(_environment, _configuration, _users, _setPassword);

    private void Configure(string connectionString) => _configuration.Global.Returns(new GlobalConfiguration(
        new DatabaseConfiguration(connectionString), new SiteConfiguration(new Uri("https://example.test")),
        new ApiConfiguration(true), new JwtConfiguration(string.Empty), new AdminConfiguration("admin", "test-password", 5),
        new StorageConfiguration("images")));
}
