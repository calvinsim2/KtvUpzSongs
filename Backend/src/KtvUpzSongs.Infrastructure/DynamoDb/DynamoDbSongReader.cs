using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using KtvUpzSongs.Core.Application.Abstractions;
using KtvUpzSongs.Core.Domain;
using KtvUpzSongs.Infrastructure.Configuration;

namespace KtvUpzSongs.Infrastructure.DynamoDb;

public sealed class DynamoDbSongReader(IAmazonDynamoDB db, 
                                       DynamoDbTables tables) : ISongReader
{
    public async Task<IReadOnlyList<Song>> GetBySessionAsync(string sessionId)
    {
        List<Song> songs = new List<Song>();
        Dictionary<string, AttributeValue>? lastKey = null;

        do
        {
            QueryRequest query = new QueryRequest
            {
                TableName = tables.Songs,
                KeyConditionExpression = "SessionId = :id",
                ExpressionAttributeValues = new()
                {
                    [":id"] = DynamoDbMapping.S(sessionId)
                },
                ConsistentRead = true
            };

            if (lastKey is { Count: > 0 })
                query.ExclusiveStartKey = lastKey;

            QueryResponse result = await db.QueryAsync(query);

            if (result.Items is not null)
                songs.AddRange(result.Items.Select(DynamoDbMapping.ToSong));

            lastKey = result.LastEvaluatedKey;
        }
        while (lastKey is { Count: > 0 });

        return songs;
    }
}
