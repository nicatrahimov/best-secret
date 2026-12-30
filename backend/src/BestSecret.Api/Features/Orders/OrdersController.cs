using BestSecret.Api.Features.Orders.Requests;
using BestSecret.Api.Features.Orders.Responses;
using BestSecret.Api.Features.Orders.Telegram;
using BestSecret.Orders.Commands;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BestSecret.Api.Features.Orders;

[ApiController]
public sealed class OrdersController(ICreateOrderCommand createOrder, IOrderAlertSignal alerts) : ControllerBase
{
    public const string RateLimitPolicy = "orders";

    [HttpPost("api/v1/orders")]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> Create([FromBody] CreateOrderRequest request)
    {
        var receipt = await createOrder.ExecuteAsync(request.ToModel());
        if (receipt.AlertRequested) alerts.Notify();

        return Ok(new CreatedOrderResponse(receipt.Number));
    }
}
