namespace BestSecret.Storage;

public interface IImageFileReader
{
    /// <summary>Opens a generated image size; returns null if it does not exist or is not a supported image path.</summary>
    Stream? OpenRead(string collection, Guid ownerId, Guid imageId, int width);
}
