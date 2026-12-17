using Mulip.Application.Library;
using Mulip.Core.Library;

namespace Mulip.Tests.Shared;

/// <summary>Testin istediği zamanı gösteren saat.</summary>
internal sealed class ManualClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;

    public TimeZoneInfo Zone { get; set; } = TimeZoneInfo.Utc;

    public override TimeZoneInfo LocalTimeZone => Zone;
}

internal static class TestData
{
    public static async Task<Guid> AddAsync(this LibraryService library, string title, string artist = "", string duration = "3:00")
    {
        var result = await library.AddSongAsync(new SongDraft(title, artist, duration));
        Assert.True(result.Succeeded, $"{title}: {result.Error}");
        return result.Id!.Value;
    }

    public static string[] Titles(this LibraryService library, string? search = null, Guid? artistId = null) =>
        [.. LibraryQueries.FindSongs(library.Current, new SongQuery(search, artistId)).Select(song => song.Song.Title)];

    public static Artist ArtistOf(this LibraryService library, Guid songId) =>
        LibraryQueries.FindSong(library.Current, songId)!.Artist;
}
