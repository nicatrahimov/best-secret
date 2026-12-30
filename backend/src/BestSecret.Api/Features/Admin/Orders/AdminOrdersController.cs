using BestSecret.Api.Features.Admin.Orders.Requests;
using BestSecret.Orders.Commands;
using BestSecret.Orders.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BestSecret.Api.Features.Admin.Orders;

[ApiController]
[Authorize]
public sealed class AdminOrdersController(
    IGetOrderPageQuery getPage,
    IGetOrderQuery getOrder,
    IGetNewOrderCountQuery getNewCount,
    ISetOrderStatusCommand setStatus) : ControllerBase
{
    [HttpGet("api/v1/admin/orders")]
    public async Task<IActionResult> GetPage([FromQuery] GetAdminOrdersRequest request) =>
        Ok(await getPage.QueryAsync(request.ToFilter()));

    [HttpGet("api/v1/admin/orders/new-count")]
    public async Task<IActionResult> GetNewCount() => Ok(new { count = await getNewCount.QueryAsync() });

    [HttpGet("api/v1/admin/orders/{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var order = await getOrder.QueryAsync(id);

        return order is null ? NotFound() : Ok(order);
    }

    [HttpPatch("api/v1/admin/orders/{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] SetOrderStatusRequest request)
    {
        await setStatus.ExecuteAsync(id, request.Status!.Value);

        return NoContent();
    }
}
