using System.Collections.Immutable;
using System.Text.Json;
using BestSecret.Api.Features.Admin.Notifications;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;
using NSubstitute;

namespace BestSecret.Api.Tests.Admin;

public sealed class AdminNotificationServiceTests
{
    private readonly IBestSecretQuery<AdminNotification> _query = Substitute.For<IBestSecretQuery<AdminNotification>>();
    private readonly IBestSecretTransactionFactory _factory = Substitute.For<IBestSecretTransactionFactory>();
    private readonly IBestSecretTransaction _transaction = Substitute.For<IBestSecretTransaction>();
    private readonly AdminNotificationService _service;

    public AdminNotificationServiceTests()
    {
        _factory.BeginAsync().Returns(_transaction);
        _service = new AdminNotificationService(_query, _factory);
    }

    [Fact]
    public async Task Recent_notifications_are_scoped_to_the_admin_read_state()
    {
        var adminId = Guid.CreateVersion7();
        _query.QueryAsync(Arg.Any<string>(), Arg.Any<object?>()).Returns(ImmutableList<AdminNotification>.Empty);
        Assert.Empty(await _service.QueryAsync(adminId));
        await _query.Received(1).QueryAsync(Arg.Is<string>(sql => sql.Contains("r.admin_id = @adminId") && sql.Contains("LIMIT 50")),
            Arg.Is<object>(parameters => JsonSerializer.SerializeToElement(parameters).GetProperty("adminId").GetGuid() == adminId));
    }

    [Fact]
    public async Task Marking_read_is_idempotent_and_specific_to_the_admin()
    {
        var admin = Guid.CreateVersion7();
        var id = Guid.CreateVersion7();
        await _service.ExecuteAsync(admin, [id, id]);
        await _transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("ON CONFLICT DO NOTHING")),
            Arg.Is<object>(parameters => JsonSerializer.SerializeToElement(parameters).GetProperty("adminId").GetGuid() == admin &&
                JsonSerializer.SerializeToElement(parameters).GetProperty("ids").GetArrayLength() == 1));
        await _transaction.Received(1).CommitAsync();
    }

    [Theory]
    [InlineData("success", false, false)]
    [InlineData("warning", true, false)]
    [InlineData("error", false, true)]
    public async Task Sync_outcome_is_persisted_with_the_correct_severity(string severity, bool warning, bool error)
    {
        var jobId = Guid.CreateVersion7();
        BirMarketSyncResult? result = error ? null : new(1, 10, 2, 3, 4, 5, 0, true, warning ? ["Warning"] : []);
        await _service.ExecuteAsync(jobId, result, error ? "Failed" : null);

        await _transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("INSERT INTO admin_notifications")),
            Arg.Is<object>(parameters => JsonSerializer.SerializeToElement(parameters).GetProperty("severity").GetString() == severity &&
                JsonSerializer.SerializeToElement(parameters).GetProperty("addedProducts").GetInt32() == (error ? 0 : 2)));
        await _transaction.Received(1).CommitAsync();
    }
}
