using System.Net;
using BestSecret.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace BestSecret.Api.IntegrationTests.Images;

public sealed class DevelopmentImagesTests(BestSecretApiFactory factory) : IClassFixture<BestSecretApiFactory>
{
    private readonly Guid _owner = Guid.CreateVersion7();
    private readonly Guid _image = Guid.CreateVersion7();

    [Fact]
    public async Task Development_serves_a_stored_image()
    {
        byte[] expected = [1, 2, 3];
        await StoreAsync(expected);
        await using var development = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        using var client = development.CreateClient();

        var response = await client.GetAsync(Url(800), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(expected, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Url(400), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Other_environments_do_not_serve_images()
    {
        await StoreAsync([1, 2, 3]);

        var response = await factory.CreateClient().GetAsync(Url(800), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private string Url(int width) => $"/images/products/{_owner}/{_image}-{width}.webp";

    private async Task StoreAsync(byte[] bytes)
    {
        var folder = Path.Combine(factory.ImagesPath, "products", _owner.ToString());
        Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(Path.Combine(folder, $"{_image}-800.webp"), bytes, TestContext.Current.CancellationToken);
    }
}
