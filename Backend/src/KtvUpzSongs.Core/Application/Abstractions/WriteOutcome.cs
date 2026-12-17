namespace KtvUpzSongs.Core.Application.Abstractions;

public enum WriteOutcome
{
    Saved,
    SessionNotFound,
    SessionClosed,
    SongNotFound,
    DuplicateVote
}
