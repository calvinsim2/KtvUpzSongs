using Amazon.DynamoDBv2;
using Amazon.Scheduler;
using KtvUpzSongs.Core.Application.Abstractions;
using KtvUpzSongs.Infrastructure.Configuration;
using KtvUpzSongs.Infrastructure.DynamoDb;
using KtvUpzSongs.Infrastructure.Scheduling;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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

    public static IServiceCollection AddSchedulerInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IAmazonScheduler>(_ => new AmazonSchedulerClient());

        services.AddSingleton<ISessionScheduler>(sp =>
            new EventBridgeSessionScheduler(
                sp.GetRequiredService<IAmazonScheduler>(),
                Environment.GetEnvironmentVariable("FINALIZER_LAMBDA_ARN")
                    ?? throw new InvalidOperationException("Finalizer Lambda ARN is missing."),
                Environment.GetEnvironmentVariable("SCHEDULER_ROLE_ARN")
                    ?? throw new InvalidOperationException("Scheduler role ARN is missing.")
            ));

        return services;
    }
}
