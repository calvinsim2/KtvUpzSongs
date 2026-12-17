namespace KtvUpzSongs.Core.Domain;

public sealed record Song(
    string SongId,
    string SongTitle,
    string SingerName,
    long VoteCount,
    long CreatedAt);
