using KtvUpzSongs.Core.Domain;

namespace KtvUpzSongs.Core.Application.Abstractions
{
    public interface IFinalizationRepository
    {
        Task<bool> TryBeginFinalizationAsync(string sessionId, long now);

        Task<bool> TryCompleteFinalizationAsync(string sessionId,
                                                IReadOnlyList<Song> topSongs,
                                                long closedAt);
    }
}
