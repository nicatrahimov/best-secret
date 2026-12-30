namespace BestSecret.Storage.Implementation;

internal sealed class ImageFileReader(IImageRootProvider rootProvider) : IImageFileReader
{
    public Stream? OpenRead(string collection, Guid ownerId, Guid imageId, int width)
    {
        if (collection is not ("products" or "categories" or "audiences" or "banners") ||
            ownerId == Guid.Empty || imageId == Guid.Empty || width is not (400 or 800 or 1600))
        {
            return null;
        }

        var path = Path.Combine(rootProvider.Root, collection, ownerId.ToString(), $"{imageId}-{width}.webp");
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }
}
