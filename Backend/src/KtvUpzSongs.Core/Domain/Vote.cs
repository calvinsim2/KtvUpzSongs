namespace KtvUpzSongs.Core.Domain;

public sealed record Vote(
    string SessionId,
    string SongId,
    string ParticipantId,
    long CreatedAt)
{
    public string VoteId => $"{SongId}#{ParticipantId}";
}
