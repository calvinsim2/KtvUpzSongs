using KtvUpzSongs.Core.Domain;

namespace KtvUpzSongs.Core.Application.DTOs;

public sealed record AddSongRequest(string? SongTitle, string? SingerName);
public sealed record VoteRequest(string? ParticipantId);
public sealed record MessageResponse(string Message);

// IsFinal distinguishes Phase 2's on-demand ranking from Phase 3's stored snapshot.
public sealed record ResultsResponse(
    string SessionId, IReadOnlyList<Song> TopSongs, bool IsFinal);
