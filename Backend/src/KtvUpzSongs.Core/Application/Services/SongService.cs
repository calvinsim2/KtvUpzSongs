using KtvUpzSongs.Core.Application.Abstractions;
using KtvUpzSongs.Core.Application.DTOs;
using KtvUpzSongs.Core.Application.Exceptions;
using KtvUpzSongs.Core.Application.Helpers;
using KtvUpzSongs.Core.Domain;

namespace KtvUpzSongs.Core.Application.Services;

public sealed class SongService(ISessionRepository sessions,
                                ISongReader songs,
                                IVotingRepository voting,
                                TimeProvider clock)
{
    public async Task<Song> AddAsync(string sessionId, AddSongRequest request)
    {
        string? title = request.SongTitle?.Trim();
        string? singer = request.SingerName?.Trim();

        if (string.IsNullOrWhiteSpace(title) || title.Length > 200 ||
            string.IsNullOrWhiteSpace(singer) || singer.Length > 100)
        {
            throw new AppException(AppError.Validation,
                "Provide a valid song title and singer.");
        }

        Song song = new Song(Guid.NewGuid().ToString("N"), title, singer, 0,
            clock.GetUtcNow().ToUnixTimeSeconds());

        WriteOutcome outcome = await voting.AddSongAsync(sessionId, song);

        EnsureSaved(outcome);
        return song;
    }

    public async Task<IReadOnlyList<Song>> GetAsync(string sessionId)
    {
        await GetRequiredSessionAsync(sessionId);
        return await songs.GetBySessionAsync(sessionId);
    }

    public async Task<MessageResponse> VoteAsync(
        string sessionId, string songId, VoteRequest request)
    {
        if (!Guid.TryParseExact(request.ParticipantId, "N", out var participant))
            throw new AppException(AppError.Validation, "Invalid participant ID.");

        Vote vote = new Vote(sessionId, songId, participant.ToString("N"),
            clock.GetUtcNow().ToUnixTimeSeconds());

        EnsureSaved(await voting.VoteAsync(vote));
        return new MessageResponse("Vote recorded successfully.");
    }

    public async Task<ResultsResponse> GetResultsAsync(string sessionId)
    {
        Session session = await GetRequiredSessionAsync(sessionId);
        long now = clock.GetUtcNow().ToUnixTimeSeconds();

        if (session.Status == SessionStatus.Closed)
        {
            if (session.TopSongs is null)
                throw new InvalidOperationException("Closed session is missing TopSongs.");

            return new(sessionId, session.TopSongs, true);
        }

        if (session.Status == SessionStatus.Finalizing)
            throw new AppException(AppError.Conflict, "Results are being finalized.");

        if (session.IsOpenAt(now))
            throw new AppException(AppError.Conflict, "Voting is still in progress.");

        if (session.Status != SessionStatus.Open)
            throw new InvalidOperationException("Unrecognized session status.");

        IReadOnlyList<Song> ranking = SongRanking.GetTopThreeSongs(await songs.GetBySessionAsync(sessionId));
        return new(sessionId, ranking, false);
    }

    private async Task<Session> GetRequiredSessionAsync(string sessionId)
    {
        return await sessions.GetAsync(sessionId) ?? 
            throw new AppException(AppError.NotFound, "Session not found.");
    }

    private static void EnsureSaved(WriteOutcome outcome)
    {
        if (outcome == WriteOutcome.Saved)
            return;

        Exception error = outcome switch
        {
            WriteOutcome.SessionNotFound =>
                new AppException(AppError.NotFound, "Session not found."),
            WriteOutcome.SessionClosed =>
                new AppException(AppError.Conflict, "Session has ended."),
            WriteOutcome.SongNotFound =>
                new AppException(AppError.NotFound, "Song not found."),
            WriteOutcome.DuplicateVote =>
                new AppException(AppError.Conflict, "You have already voted for this song."),
            _ => new InvalidOperationException("Unexpected write outcome.")
        };

        throw error;
    }
}
