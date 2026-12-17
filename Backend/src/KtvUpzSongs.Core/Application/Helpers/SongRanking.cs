using KtvUpzSongs.Core.Domain;

namespace KtvUpzSongs.Core.Application.Helpers;

public static class SongRanking
{
    public static IReadOnlyList<Song> GetTopThreeSongs(IEnumerable<Song> songs)
    {
        return songs
            .OrderByDescending(song => song.VoteCount)
            .ThenBy(song => song.CreatedAt)
            .ThenBy(song => song.SongId, StringComparer.Ordinal)
            .Take(3)
            .ToArray();
    }
}
