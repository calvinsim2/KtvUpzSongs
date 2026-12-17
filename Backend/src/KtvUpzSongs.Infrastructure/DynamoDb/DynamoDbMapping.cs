using Amazon.DynamoDBv2.Model;
using KtvUpzSongs.Core.Domain;
using System.Globalization;

namespace KtvUpzSongs.Infrastructure.DynamoDb;

internal static class DynamoDbMapping
{
    internal static AttributeValue S(string value) => new() { S = value };

    internal static AttributeValue N(long value)
        => new() { N = value.ToString(CultureInfo.InvariantCulture) };

    internal static long ReadNumber(AttributeValue value)
        => long.Parse(value.N, CultureInfo.InvariantCulture);

    internal static Dictionary<string, AttributeValue> SessionKey(string sessionId) =>
        new() { ["SessionId"] = S(sessionId) };

    internal static Dictionary<string, AttributeValue> SongKey(
        string sessionId, string songId) =>
        new() { ["SessionId"] = S(sessionId), ["SongId"] = S(songId) };

    internal static Dictionary<string, AttributeValue> VoteKey(Vote vote) =>
        new() { ["SessionId"] = S(vote.SessionId), ["VoteId"] = S(vote.VoteId) };

    internal static Dictionary<string, AttributeValue> SessionItem(Session session)
        => new()
        {
            ["SessionId"] = S(session.SessionId),
            ["SessionName"] = S(session.SessionName),
            ["Status"] = S(session.Status),
            ["CreatedAt"] = N(session.CreatedAt),
            ["ExpiresAt"] = N(session.ExpiresAt)
        };

    internal static Dictionary<string, AttributeValue> SongItem(
        string sessionId, Song song) => new()
        {
            ["SessionId"] = S(sessionId),
            ["SongId"] = S(song.SongId),
            ["SongTitle"] = S(song.SongTitle),
            ["SingerName"] = S(song.SingerName),
            ["VoteCount"] = N(song.VoteCount),
            ["CreatedAt"] = N(song.CreatedAt)
        };

    internal static Dictionary<string, AttributeValue> VoteItem(Vote vote) => new()
        {
            ["SessionId"] = S(vote.SessionId),
            ["VoteId"] = S(vote.VoteId),
            ["SongId"] = S(vote.SongId),
            ["ParticipantId"] = S(vote.ParticipantId),
            ["CreatedAt"] = N(vote.CreatedAt)
        };

    internal static Song ToSong(Dictionary<string, AttributeValue> item) => new(
        item["SongId"].S, item["SongTitle"].S, item["SingerName"].S,
        ReadNumber(item["VoteCount"]), ReadNumber(item["CreatedAt"]));

    internal static Session ToSession(Dictionary<string, AttributeValue> item)
    {
        long? closedAt = item.TryGetValue("ClosedAt", out var closed)
            ? ReadNumber(closed) : null;

        IReadOnlyList<Song>? topSongs = null;
        if (item.TryGetValue("TopSongs", out var ranked))
        {
            // Finalizer will persist a DynamoDB List of Song maps with PascalCase keys.
            topSongs = ranked.L?.Select(entry => ToSong(entry.M)).ToArray()
                ?? Array.Empty<Song>();
        }

        return new Session(
            item["SessionId"].S, item["SessionName"].S, item["Status"].S,
            ReadNumber(item["CreatedAt"]), ReadNumber(item["ExpiresAt"]),
            closedAt, topSongs);
    }
}
