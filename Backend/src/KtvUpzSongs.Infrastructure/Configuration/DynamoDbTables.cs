namespace KtvUpzSongs.Infrastructure.Configuration;

public sealed record DynamoDbTables(string Sessions, string Songs, string Votes)
{
    public static DynamoDbTables FromEnvironment() => new(
        Environment.GetEnvironmentVariable("SESSIONS_TABLE") ?? "KtvUpzSongs-Sessions",
        Environment.GetEnvironmentVariable("SONGS_TABLE") ?? "KtvUpzSongs-Songs",
        Environment.GetEnvironmentVariable("VOTES_TABLE") ?? "KtvUpzSongs-Votes");
}
