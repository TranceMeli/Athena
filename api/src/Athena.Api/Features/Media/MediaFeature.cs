using Athena.Api.Common.Contracts;

namespace Athena.Api.Features.Media;

public static class MediaFeature
{
    public static IServiceCollection AddMediaFeature(this IServiceCollection services)
    {
        services.AddSingleton<IMediaStorage, LocalDiskMediaStorage>();
        services.AddScoped<IProfileImages, ProfileImages>();
        services.AddScoped<IProfileAudio, ProfileAudio>();
        services.AddScoped<IMediaCleanup, MediaCleanup>();
        services.AddScoped<IMediaArchive, MediaArchive>();
        return services;
    }
}
