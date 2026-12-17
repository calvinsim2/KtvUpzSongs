namespace KtvUpzSongs.Core.Application.DTOs;

public sealed record CreateSessionRequest(string? SessionName);

public sealed record CreateSessionResponse(
    string SessionId, string SessionName, string Status,
    long CreatedAt, long ExpiresAt);

public sealed record SessionResponse(
    string SessionId, string SessionName, string Status,
    long CreatedAt, long ExpiresAt, bool IsOpen);

public sealed record JoinSessionResponse(
    string SessionId, string ParticipantId, long ExpiresAt);
