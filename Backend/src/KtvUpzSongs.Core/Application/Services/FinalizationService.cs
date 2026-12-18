using KtvUpzSongs.Core.Application.Abstractions;
using KtvUpzSongs.Core.Application.Helpers;
using KtvUpzSongs.Core.Domain;

namespace KtvUpzSongs.Core.Application.Services
{
    public sealed class FinalizationService(ISessionRepository sessions, 
                                            ISongReader songs, 
                                            IFinalizationRepository finalization,
                                            TimeProvider clock)
    {
        // Achieving Idempotency - more than one Lambda invocation could attempt to finalize the same KTV session
        public async Task<string> FinalizeAsync(string sessionId)
        {
            Session? session = await sessions.GetAsync(sessionId);

            if (session is null) 
                return "SessionNotFound";

            if (session.Status == SessionStatus.Closed) 
                return "AlreadyClosed";

            if (session.Status == SessionStatus.Open)
            {
                long now = clock.GetUtcNow().ToUnixTimeSeconds();

                if (session.ExpiresAt > now) 
                    return "SessionNotExpired";

                // attempt to update the session status in DynamoDB from OPEN to FINALIZING
                await finalization.TryBeginFinalizationAsync(sessionId, now);

                // Read the latest state after attempting the conditional transition.
                // updating the record in DynamoDB from "OPEN" to "FINALIZING" does not update this session instance we have in memory,
                // thus we need to read it again to obtain the latest state.
                session = await sessions.GetAsync(sessionId) ?? 
                                throw new InvalidOperationException("Session no longer exists.");
            }

            // another lambda invocation might already have changed the session status.
            if (session.Status == SessionStatus.Closed) 
                return "AlreadyClosed";

            if (session.Status != SessionStatus.Finalizing)
                throw new InvalidOperationException("Session could not enter finalizing state.");

            IReadOnlyList<Song> allSongs = await songs.GetBySessionAsync(sessionId);

            IReadOnlyList<Song> topSongs = SongRanking.GetTopThreeSongs(allSongs);

            long closedAt = clock.GetUtcNow().ToUnixTimeSeconds();

            // attempt to update the session status in DynamoDB from FINALIZING to CLOSED
            bool completed = await finalization.TryCompleteFinalizationAsync(sessionId, 
                                                                             topSongs, 
                                                                             closedAt);

            if (completed)
                return "Finalized";

            // Similarly, we need to check the session latest state again.
            // Another Lambda invocation may have completed it, or our finalization was unsuccessful.
            Session? latestSession = await sessions.GetAsync(sessionId);

            // If the session is already closed, it means another Lambda invocation completed the finalization.
            if (latestSession?.Status == SessionStatus.Closed)
                return "AlreadyClosed";

            // else, we attempted to finalize the session but failed to update the record in DynamoDB from FINALIZING to CLOSED.
            throw new InvalidOperationException(
                "Session finalization could not be completed.");
        }
    }
}
