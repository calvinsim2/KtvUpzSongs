using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using KtvUpzSongs.Core.Application.Abstractions;
using KtvUpzSongs.Core.Domain;
using KtvUpzSongs.Infrastructure.Configuration;

namespace KtvUpzSongs.Infrastructure.DynamoDb;

public sealed class DynamoDbSessionRepository(
    IAmazonDynamoDB db, DynamoDbTables tables) : ISessionRepository
{
    public async Task CreateAsync(Session session)
    {
        await db.PutItemAsync(new PutItemRequest
        {
            TableName = tables.Sessions,
            Item = DynamoDbMapping.SessionItem(session),
            ConditionExpression = "attribute_not_exists(SessionId)"
        });
    }

    public async Task<Session?> GetAsync(string sessionId)
    {
        GetItemResponse response = await db.GetItemAsync(new GetItemRequest
        {
            TableName = tables.Sessions,
            Key = DynamoDbMapping.SessionKey(sessionId),
            ConsistentRead = true
        });

        return response.Item is { Count: > 0 }
            ? DynamoDbMapping.ToSession(response.Item)
            : null;
    }
}
