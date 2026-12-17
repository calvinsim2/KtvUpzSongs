using KtvUpzSongs.Core.Domain;

namespace KtvUpzSongs.Core.Application.Abstractions;

// The future Finalizer needs this read-only contract, not voting permissions.
public interface ISongReader
{
    Task<IReadOnlyList<Song>> GetBySessionAsync(string sessionId);
}
