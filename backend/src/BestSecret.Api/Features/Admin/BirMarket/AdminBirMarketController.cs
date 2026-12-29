using BestSecret.Api.Features.Import.BirMarket;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BestSecret.Api.Features.Admin.BirMarket;

[ApiController]
[Authorize]
public sealed class AdminBirMarketController(IGetBirMarketStoresQuery stores, ISaveBirMarketStoreCommand save,
    ISetBirMarketStoreEnabledCommand setEnabled, IBirMarketSyncJobs jobs) : ControllerBase
{
    [HttpGet("api/v1/admin/birmarket/stores")]
    public async Task<IActionResult> GetStores() => Ok(await stores.QueryAsync());

    [HttpPost("api/v1/admin/birmarket/stores")]
    public async Task<IActionResult> CreateStore([FromBody] SaveBirMarketStoreRequest request)
    {
        if (jobs.Query().State is "queued" or "running") return Problem(statusCode: 409, detail: "Wait until sync has finished.");
        var store = await save.ExecuteAsync(request);
        return Created("/api/v1/admin/birmarket/stores", store);
    }

    [HttpPatch("api/v1/admin/birmarket/stores/{id:guid}")]
    public async Task<IActionResult> SetEnabled(Guid id, [FromBody] SetBirMarketStoreEnabledRequest request)
    {
        if (jobs.Query().State is "queued" or "running") return Problem(statusCode: 409, detail: "Wait until sync has finished.");
        return await setEnabled.ExecuteAsync(id, request.IsEnabled) ? NoContent() : NotFound();
    }

    [HttpGet("api/v1/admin/birmarket/sync")]
    public IActionResult GetSync() => Ok(jobs.Query());

    [HttpPost("api/v1/admin/birmarket/sync")]
    public IActionResult StartSync() => Accepted(jobs.Start());
}
