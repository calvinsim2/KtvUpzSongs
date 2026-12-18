using Amazon.DynamoDBv2;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using KtvUpzSongs.Core.Application.Abstractions;
using KtvUpzSongs.Infrastructure.Configuration;
using KtvUpzSongs.Infrastructure.DynamoDb;

namespace KtvUpzSongs.Infrastructure;

public static class DependencyInjection
{
    // Both Lambda entry points can reuse the shared session and song-reader setup.
    public static IServiceCollection AddDynamoDbInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.TryAddSingleton(DynamoDbTables.FromEnvironment());
        services.TryAddSingleton<IAmazonDynamoDB>(_ => new AmazonDynamoDBClient());
        services.TryAddSingleton<ISessionRepository, DynamoDbSessionRepository>();
        services.TryAddSingleton<ISongReader, DynamoDbSongReader>();
        return services;
    }

    // Only register the voting writer in API Lambda.
    public static IServiceCollection AddVotingInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton<IVotingRepository, DynamoDbVotingRepository>();
        return services;
    }

    public static IServiceCollection AddFinalizationInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton<IFinalizationRepository, DynamoDbFinalizationRepository>();

        return services;
    }
}
