using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using KtvUpzSongs.Core.Application.Abstractions;
using KtvUpzSongs.Core.Domain;
using KtvUpzSongs.Infrastructure.Configuration;

namespace KtvUpzSongs.Infrastructure.DynamoDb;

public sealed class DynamoDbFinalizationRepository(IAmazonDynamoDB db,
                                                   DynamoDbTables tables) : IFinalizationRepository
{
    public async Task<bool> TryBeginFinalizationAsync(string sessionId, long now)
    {
        UpdateItemRequest request = new UpdateItemRequest
        {
            TableName = tables.Sessions,

            Key = DynamoDbMapping.SessionKey(sessionId),

            UpdateExpression =
                "SET #status = :finalizing",

            ConditionExpression =
                "#status = :open AND #expires <= :now",

            ExpressionAttributeNames = new()
            {
                ["#status"] = "Status",
                ["#expires"] = "ExpiresAt"
            },

            ExpressionAttributeValues = new()
            {
                [":open"] =
                    DynamoDbMapping.S(SessionStatus.Open),

                [":finalizing"] =
                    DynamoDbMapping.S(SessionStatus.Finalizing),

                [":now"] = DynamoDbMapping.N(now)
            }
        };

        return await TryUpdateAsync(request);
    }

    public async Task<bool> TryCompleteFinalizationAsync(string sessionId,
                                                         IReadOnlyList<Song> topSongs,
                                                         long closedAt)
    {
        List<AttributeValue> rankedSongs = topSongs.Select(song =>
            new AttributeValue
            {
                M = new()
                {
                    ["SongId"] =
                        DynamoDbMapping.S(song.SongId),

                    ["SongTitle"] =
                        DynamoDbMapping.S(song.SongTitle),

                    ["SingerName"] =
                        DynamoDbMapping.S(song.SingerName),

                    ["VoteCount"] =
                        DynamoDbMapping.N(song.VoteCount),

                    ["CreatedAt"] =
                        DynamoDbMapping.N(song.CreatedAt)
                }
            }).ToList();

        UpdateItemRequest request = new UpdateItemRequest
        {
            TableName = tables.Sessions,

            Key = DynamoDbMapping.SessionKey(sessionId),

            UpdateExpression =
                "SET #status = :closed, " +
                "ClosedAt = :closedAt, " +
                "TopSongs = :topSongs",

            ConditionExpression =
                "#status = :finalizing",

            ExpressionAttributeNames = new()
            {
                ["#status"] = "Status"
            },

            ExpressionAttributeValues = new()
            {
                [":finalizing"] =
                    DynamoDbMapping.S(SessionStatus.Finalizing),

                [":closed"] =
                    DynamoDbMapping.S(SessionStatus.Closed),

                [":closedAt"] =
                    DynamoDbMapping.N(closedAt),

                [":topSongs"] = new AttributeValue
                {
                    L = rankedSongs
                }
            }
        };

        return await TryUpdateAsync(request);
    }

    private async Task<bool> TryUpdateAsync(
        UpdateItemRequest request)
    {
        try
        {
            await db.UpdateItemAsync(request);
            return true;
        }
        catch (ConditionalCheckFailedException)
        {
            return false;
        }
    }
}