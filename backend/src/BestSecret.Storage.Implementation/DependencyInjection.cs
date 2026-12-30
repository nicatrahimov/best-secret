using Microsoft.Extensions.DependencyInjection;

namespace BestSecret.Storage.Implementation;

public static class DependencyInjection
{
    public static IServiceCollection AddBestSecretStorage(this IServiceCollection services)
    {
        services.AddSingleton<IImageRootProvider, ImageRootProvider>();
        services.AddSingleton<IImageProcessor, ImageProcessor>();
        services.AddSingleton<IImageStore, ImageStore>();
        services.AddSingleton<IImageFileReader, ImageFileReader>();

        return services;
    }
}
