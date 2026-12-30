using BestSecret.Storage;
using Microsoft.AspNetCore.Mvc;

namespace BestSecret.Api.Features.Images;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class DevelopmentImagesController(IWebHostEnvironment environment, IImageFileReader images) : ControllerBase
{
    [HttpGet("images/{collection}/{ownerId:guid}/{imageId:guid}-{width:int}.webp")]
    [HttpHead("images/{collection}/{ownerId:guid}/{imageId:guid}-{width:int}.webp")]
    public IActionResult Get(string collection, Guid ownerId, Guid imageId, int width)
    {
        // In production, Caddy serves media from the shared images volume instead.
        if (!environment.IsDevelopment()) return NotFound();

        var stream = images.OpenRead(collection, ownerId, imageId, width);
        return stream is null ? NotFound() : File(stream, "image/webp", enableRangeProcessing: true);
    }
}
