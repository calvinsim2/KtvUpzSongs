using Amazon.DynamoDBv2.Model;
using KtvUpzSongs.Core.Domain;
using KtvUpzSongs.Infrastructure.Configuration;

namespace KtvUpzSongs.Infrastructure.DynamoDb;

internal static class DynamoDbTransactions
{
    internal static TransactWriteItem CheckSessionIsOpen(
        DynamoDbTables tables, string sessionId, long now) => new()
    {
        ConditionCheck = new ConditionCheck
        {
            TableName = tables.Sessions,
            Key = DynamoDbMapping.SessionKey(sessionId),
            ConditionExpression = "#status = :open AND #expires > :now",
            ExpressionAttributeNames = new()
            {
                ["#status"] = "Status",
                ["#expires"] = "ExpiresAt"
            },
            ExpressionAttributeValues = new()
            {
                [":open"] = DynamoDbMapping.S(SessionStatus.Open),
                [":now"] = DynamoDbMapping.N(now)
            }
        }
    };
}
