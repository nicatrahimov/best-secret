using SkiaSharp;

namespace BestSecret.Api.Features.Import;

internal sealed class ImportImageVerifier : IImportImageVerifier
{
    public void Verify(Stream stream)
    {
        try
        {
            using var data = SKData.Create(stream);
            using var codec = data.Size == 0 ? null : SKCodec.Create(data);
            if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp) ||
                (long)codec.Info.Width * codec.Info.Height > 40_000_000)
                throw new InvalidDataException("Image is not a supported JPEG, PNG or WebP or exceeds the pixel limit.");
            using var decoded = SKBitmap.Decode(codec);
            if (decoded is null) throw new InvalidDataException("Image could not be decoded.");
        }
        finally
        {
            stream.Position = 0;
        }
    }
}
