using Microsoft.Extensions.DependencyInjection;
using KtvUpzSongs.Core.Application.Services;
using KtvUpzSongs.Infrastructure;

namespace KtvUpzSongs.Finalizer;

internal static class Bootstrapper
{
    internal static IServiceProvider Services { get; } = Build();

    private static IServiceProvider Build()
    {
        ServiceCollection services = new ServiceCollection();

        services.AddDynamoDbInfrastructure()
                .AddFinalizationInfrastructure();

        services.AddSingleton<FinalizationService>();

        return services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });
    }
}