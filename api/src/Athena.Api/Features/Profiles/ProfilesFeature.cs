using Athena.Api.Common.Contracts;

namespace Athena.Api.Features.Profiles;

public static class ProfilesFeature
{
    public static IServiceCollection AddProfilesFeature(this IServiceCollection services)
    {
        services.AddScoped<IProfileProvisioning, ProfileProvisioning>();
        services.AddScoped<IProfileLookup, ProfileLookup>();
        return services;
    }
}
