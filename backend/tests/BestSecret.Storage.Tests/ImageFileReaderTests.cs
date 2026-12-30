using BestSecret.Storage.Implementation;
using NSubstitute;

namespace BestSecret.Storage.Tests;

public sealed class ImageFileReaderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bs-image-reader-" + Guid.NewGuid().ToString("N"));
    private readonly ImageFileReader _reader;

    public ImageFileReaderTests()
    {
        var rootProvider = Substitute.For<IImageRootProvider>();
        rootProvider.Root.Returns(_root);
        _reader = new ImageFileReader(rootProvider);
    }

    [Theory]
    [InlineData("products", 800)]
    [InlineData("categories", 400)]
    [InlineData("audiences", 1600)]
    [InlineData("banners", 800)]
    public async Task OpenRead_returns_stored_bytes(string collection, int width)
    {
        var owner = Guid.CreateVersion7();
        var image = Guid.CreateVersion7();
        var folder = Path.Combine(_root, collection, owner.ToString());
        Directory.CreateDirectory(folder);
        byte[] expected = [1, 2, 3];
        await File.WriteAllBytesAsync(Path.Combine(folder, $"{image}-{width}.webp"), expected, TestContext.Current.CancellationToken);

        using var stream = _reader.OpenRead(collection, owner, image, width);
        Assert.NotNull(stream);
        using var result = new MemoryStream();
        await stream.CopyToAsync(result, TestContext.Current.CancellationToken);
        Assert.Equal(expected, result.ToArray());
    }

    [Fact]
    public void OpenRead_returns_null_for_missing_file_or_invalid_path()
    {
        var owner = Guid.CreateVersion7();
        var image = Guid.CreateVersion7();
        Assert.Null(_reader.OpenRead("products", owner, image, 800));
        Assert.Null(_reader.OpenRead("../evil", owner, image, 800));
        Assert.Null(_reader.OpenRead("products", owner, image, 999));
        Assert.Null(_reader.OpenRead("products", Guid.Empty, image, 800));
        Assert.Null(_reader.OpenRead("products", owner, Guid.Empty, 800));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
