using KtvUpzSongs.Core.Domain;

namespace KtvUpzSongs.Core.Application.Abstractions;

public interface ISessionRepository
{
    Task CreateAsync(Session session);
    Task<Session?> GetAsync(string sessionId);
}
