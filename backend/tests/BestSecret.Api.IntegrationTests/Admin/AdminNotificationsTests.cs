using System.Net;
using System.Net.Http.Json;
using BestSecret.Api.Features.Admin.Notifications;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Api.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace BestSecret.Api.IntegrationTests.Admin;

public sealed class AdminNotificationsTests(BestSecretApiFactory factory) : IClassFixture<BestSecretApiFactory>
{
    [Fact]
    public async Task Admin_reads_persisted_notifications_and_marks_them_read()
    {
        var ct = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("api/v1/admin/notifications", ct)).StatusCode);
        using var client = await factory.CreateAdminClientAsync();
        var jobId = Guid.CreateVersion7();
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISaveAdminNotificationCommand>()
            .ExecuteAsync(jobId, new BirMarketSyncResult(1, 8, 3, 2, 1, 0, 0, true, ["Warning"]), null);

        var before = await client.GetFromJsonAsync<AdminNotification[]>("api/v1/admin/notifications", ct);
        var item = Assert.Single(before!, item => item.Id == jobId);
        Assert.False(item.IsRead);
        Assert.Equal("warning", item.Severity);
        Assert.Equal(3, item.AddedProducts);
        Assert.Equal(1, item.WarningCount);
        var response = await client.PatchAsJsonAsync("api/v1/admin/notifications/read", new[] { jobId }, ct);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var after = await client.GetFromJsonAsync<AdminNotification[]>("api/v1/admin/notifications", ct);
        Assert.True(Assert.Single(after!, item => item.Id == jobId).IsRead);
    }
}
