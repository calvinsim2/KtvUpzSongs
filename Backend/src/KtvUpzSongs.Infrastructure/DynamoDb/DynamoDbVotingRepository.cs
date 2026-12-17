using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using KtvUpzSongs.Core.Application.Abstractions;
using KtvUpzSongs.Core.Domain;
using KtvUpzSongs.Infrastructure.Configuration;

namespace KtvUpzSongs.Infrastructure.DynamoDb;

public sealed class DynamoDbVotingRepository(
    IAmazonDynamoDB db,
    DynamoDbTables tables,
    ISessionRepository sessions,
    TimeProvider clock) : IVotingRepository
{
    public async Task<WriteOutcome> AddSongAsync(string sessionId, Song song)
    {
        long now = clock.GetUtcNow().ToUnixTimeSeconds();

        try
        {
            await db.TransactWriteItemsAsync(new TransactWriteItemsRequest
            {
                TransactItems = new()
                {
                    DynamoDbTransactions.CheckSessionIsOpen(tables, sessionId, now),
                    new TransactWriteItem
                    {
                        Put = new Put
                        {
                            TableName = tables.Songs,
                            Item = DynamoDbMapping.SongItem(sessionId, song),
                            ConditionExpression = "attribute_not_exists(SongId)"
                        }
                    }
                }
            });
            return WriteOutcome.Saved;
        }
        catch (TransactionCanceledException)
        {
            WriteOutcome? outcome = await InspectSessionAsync(sessionId);
            if (outcome is not null)
                return outcome.Value;

            // Unexpected conflict or infrastructure issue: preserve original exception.
            throw;
        }
    }

    public async Task<WriteOutcome> VoteAsync(Vote vote)
    {
        long now = clock.GetUtcNow().ToUnixTimeSeconds();

        try
        {
            await db.TransactWriteItemsAsync(new TransactWriteItemsRequest
            {
                TransactItems = new()
                {
                    // 1. Deadline/status condition.
                    DynamoDbTransactions.CheckSessionIsOpen(tables, vote.SessionId, now),

                    // 2. Unique, per-song participant vote receipt.
                    new TransactWriteItem
                    {
                        Put = new Put
                        {
                            TableName = tables.Votes,
                            Item = DynamoDbMapping.VoteItem(vote),
                            ConditionExpression = "attribute_not_exists(VoteId)"
                        }
                    },

                    // 3. Atomic increment only if the song exists.
                    new TransactWriteItem
                    {
                        Update = new Update
                        {
                            TableName = tables.Songs,
                            Key = DynamoDbMapping.SongKey(vote.SessionId, vote.SongId),
                            UpdateExpression = "ADD VoteCount :increment",
                            ConditionExpression = "attribute_exists(SongId)",
                            ExpressionAttributeValues = new()
                            {
                                [":increment"] = DynamoDbMapping.N(1)
                            }
                        }
                    }
                }
            });
            return WriteOutcome.Saved;
        }
        catch (TransactionCanceledException)
        {
            WriteOutcome? outcome = await InspectSessionAsync(vote.SessionId);
            if (outcome is not null)
                return outcome.Value;

            if (!await ExistsAsync(tables.Songs,
                DynamoDbMapping.SongKey(vote.SessionId, vote.SongId)))
                return WriteOutcome.SongNotFound;

            if (await ExistsAsync(tables.Votes, DynamoDbMapping.VoteKey(vote)))
                return WriteOutcome.DuplicateVote;

            // E.g. concurrent transaction conflict/throttling. Do not mislabel as duplicate.
            throw;
        }
    }

    private async Task<WriteOutcome?> InspectSessionAsync(string sessionId)
    {
        Session? session = await sessions.GetAsync(sessionId);

        if (session is null)
            return WriteOutcome.SessionNotFound;

        if (!session.IsOpenAt(clock.GetUtcNow().ToUnixTimeSeconds()))
            return WriteOutcome.SessionClosed;

        return null;
    }

    private async Task<bool> ExistsAsync(
        string table, Dictionary<string, AttributeValue> key)
    {
        GetItemResponse? result = await db.GetItemAsync(new GetItemRequest
        {
            TableName = table,
            Key = key,
            ConsistentRead = true
        });

        return result.Item is { Count: > 0 };
    }
}
