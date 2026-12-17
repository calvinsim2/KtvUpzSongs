using KtvUpzSongs.Core.Domain;

namespace KtvUpzSongs.Core.Application.Abstractions;

public interface IVotingRepository
{
    // Implementations must verify session state and deadline atomically with writes.
    Task<WriteOutcome> AddSongAsync(string sessionId, Song song);

    // The vote receipt and counter increment must be a single atomic operation.
    Task<WriteOutcome> VoteAsync(Vote vote);
}
