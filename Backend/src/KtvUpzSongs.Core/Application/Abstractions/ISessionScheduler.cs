namespace KtvUpzSongs.Core.Application.Abstractions
{
    public interface ISessionScheduler
    {
        Task ScheduleFinalizationAsync(string sessionId,
                                       long expiresAt,
                                       CancellationToken ct = default);
    }
}
