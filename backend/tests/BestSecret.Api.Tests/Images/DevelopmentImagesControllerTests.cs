using BestSecret.Api.Features.Images;
using BestSecret.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace BestSecret.Api.Tests.Images;

public sealed class DevelopmentImagesControllerTests
{
    private readonly IWebHostEnvironment _environment = Substitute.For<IWebHostEnvironment>();
    private readonly IImageFileReader _reader = Substitute.For<IImageFileReader>();

    [Fact]
    public void Get_returns_webp_in_development()
    {
        _environment.EnvironmentName.Returns(Environments.Development);
        var owner = Guid.CreateVersion7();
        var image = Guid.CreateVersion7();
        using var stream = new MemoryStream([1, 2, 3]);
        _reader.OpenRead("products", owner, image, 800).Returns(stream);

        var result = Assert.IsType<FileStreamResult>(new DevelopmentImagesController(_environment, _reader).Get("products", owner, image, 800));
        Assert.Equal("image/webp", result.ContentType);
        Assert.True(result.EnableRangeProcessing);
        Assert.Same(stream, result.FileStream);
    }

    [Fact]
    public void Get_returns_not_found_for_missing_image()
    {
        _environment.EnvironmentName.Returns(Environments.Development);
        Assert.IsType<NotFoundResult>(new DevelopmentImagesController(_environment, _reader).Get("products", Guid.CreateVersion7(), Guid.CreateVersion7(), 800));
    }

    [Fact]
    public void Get_does_not_open_files_in_production()
    {
        _environment.EnvironmentName.Returns(Environments.Production);
        Assert.IsType<NotFoundResult>(new DevelopmentImagesController(_environment, _reader).Get("products", Guid.CreateVersion7(), Guid.CreateVersion7(), 800));
        _reader.DidNotReceiveWithAnyArgs().OpenRead(default!, default, default, default);
    }
}
