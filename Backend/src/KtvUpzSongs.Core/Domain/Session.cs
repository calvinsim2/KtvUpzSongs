namespace KtvUpzSongs.Core.Domain;

public sealed record Session(
    string SessionId,
    string SessionName,
    string Status,
    long CreatedAt,
    long ExpiresAt,
    long? ClosedAt = null,
    IReadOnlyList<Song>? TopSongs = null)
{
    public bool IsOpenAt(long unixTime)
        => Status == SessionStatus.Open && unixTime < ExpiresAt;
}
