using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PositiveRate.Authoring;

public static class AuthoringSetup
{
    /// <summary>The host adds the two things only it knows: an <see cref="IDraftPlace"/> and an <see cref="IAuthoringHost"/>.</summary>
    public static IServiceCollection AddAuthoring(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<DraftFolders>();
        services.AddSingleton<DraftState>();
        services.AddSingleton<DraftHistory>();
        services.AddSingleton<Presets>();
        services.AddSingleton<DraftRegrade>();
        services.AddSingleton<DraftFiles>();
        services.AddSingleton<DraftLessons>();
        services.AddSingleton<Drafts>();
        services.AddSingleton<DraftCreator>();
        services.AddSingleton<DraftTrial>();
        services.AddSingleton<DraftArchive>();
        return services;
    }
}
