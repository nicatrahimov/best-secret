using BestSecret.Api.Features.Import;
using SkiaSharp;

namespace BestSecret.Api.Tests.Import;

public sealed class ImportImageVerifierTests
{
    [Fact]
    public void Valid_image_is_verified_and_rewound_for_storage()
    {
        using var bitmap = new SKBitmap(2, 2);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream(data.ToArray());
        new ImportImageVerifier().Verify(stream);
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void Invalid_image_is_rejected_and_rewound()
    {
        using var stream = new MemoryStream([1, 2, 3, 4]);
        Assert.Throws<InvalidDataException>(() => new ImportImageVerifier().Verify(stream));
        Assert.Equal(0, stream.Position);
    }
}
