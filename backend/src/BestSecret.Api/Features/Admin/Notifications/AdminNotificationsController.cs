using System.Collections.Immutable;
using BestSecret.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BestSecret.Api.Features.Admin.Notifications;

[ApiController]
[Authorize]
public sealed class AdminNotificationsController(ICurrentAdmin admin, IGetAdminNotificationsQuery query, IMarkAdminNotificationsReadCommand markRead) : ControllerBase
{
    [HttpGet("api/v1/admin/notifications")]
    public async Task<IActionResult> Get() => Ok(await query.QueryAsync(admin.Id));

    [HttpPatch("api/v1/admin/notifications/read")]
    public async Task<IActionResult> MarkRead([FromBody] ImmutableList<Guid> ids)
    {
        if (ids is null || ids.Count > 50 || ids.Contains(Guid.Empty)) return BadRequest();
        await markRead.ExecuteAsync(admin.Id, ids);
        return NoContent();
    }
}
