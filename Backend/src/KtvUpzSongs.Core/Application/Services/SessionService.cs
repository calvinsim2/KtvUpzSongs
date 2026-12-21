using KtvUpzSongs.Core.Application.Abstractions;
using KtvUpzSongs.Core.Application.DTOs;
using KtvUpzSongs.Core.Application.Exceptions;
using KtvUpzSongs.Core.Domain;

namespace KtvUpzSongs.Core.Application.Services;

public sealed class SessionService(ISessionRepository sessions,
                                   ISessionScheduler sessionScheduler,
                                   TimeProvider clock)
{
    private const int DurationSeconds = 15 * 60;

    public async Task<CreateSessionResponse> CreateAsync(CreateSessionRequest request)
    {
        string? name = request.SessionName?.Trim();

        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
            throw new AppException(AppError.Validation, "Provide a valid session name.");

        long now = clock.GetUtcNow().ToUnixTimeSeconds();

        Session session = new Session(Guid.NewGuid().ToString("N"), 
                                      name, 
                                      SessionStatus.Open,
                                      now, 
                                      now + DurationSeconds);

        try
        {
            await sessions.CreateAsync(session);

            
        }
        catch(Exception ex)
        {
            throw new AppException(AppError.Internal, $"Failed to create session - {ex.Message}");
        }

        try
        {
            await sessionScheduler.ScheduleFinalizationAsync(session.SessionId,
                                                             session.ExpiresAt);

            return new CreateSessionResponse(session.SessionId, session.SessionName, session.Status,
                                             session.CreatedAt, session.ExpiresAt);
        }
        catch (Exception ex)
        {
            throw new AppException(AppError.Internal, $"Failed to create session SCHEDULER - {ex.Message}");
        }

    }

    public async Task<SessionResponse> GetAsync(string sessionId)
    {
        Session session = await GetRequiredAsync(sessionId);
        bool isOpen = session.IsOpenAt(clock.GetUtcNow().ToUnixTimeSeconds());

        return new SessionResponse(session.SessionId, session.SessionName, session.Status,
            session.CreatedAt, session.ExpiresAt, isOpen);
    }

    public async Task<JoinSessionResponse> JoinAsync(string sessionId)
    {
        Session session = await GetRequiredAsync(sessionId);

        if (!session.IsOpenAt(clock.GetUtcNow().ToUnixTimeSeconds()))
            throw new AppException(AppError.Conflict, "Session has ended.");

        // Client should retain this ID for the session.
        return new JoinSessionResponse(session.SessionId, 
                                       Guid.NewGuid().ToString("N"), 
                                       session.ExpiresAt);
    }

    private async Task<Session> GetRequiredAsync(string sessionId)
    {
        return await sessions.GetAsync(sessionId)
            ?? throw new AppException(AppError.NotFound, "Session not found.");
    }

}
