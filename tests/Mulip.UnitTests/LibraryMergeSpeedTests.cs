using System.Diagnostics;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Core.Library;

namespace Mulip.UnitTests;

[Collection(TimedTests.Name)]
public sealed class LibraryMergeSpeedTests
{
    [Fact]
    public void Ten_thousand_songs_with_many_trashed_are_merged_quickly()
    {
        var now = DateTimeOffset.UnixEpoch;
        var songs = Enumerable.Range(0, 10_000).Select(index => new Song
        {
            Id = Guid.NewGuid(), Title = $"Şarkı {index}", Duration = new(180), AddedAt = now, LastModifiedAt = now,
        }).ToList();
        var list = new Playlist { Id = Guid.NewGuid(), Name = "Liste", CreatedAt = now, LastModifiedAt = now };
        var here = LibraryData.Empty with
        {
            Songs = songs,
            SongArtists = [.. songs.Select(song => SongArtistRelation.CreatePrimary(song.Id, Artist.Unknown.Id, now))],
            Playlists = [list],
            PlaylistTracks = [.. songs.Select((song, index) => new PlaylistTrack
            {
                Id = Guid.NewGuid(), PlaylistId = list.Id, SongId = song.Id, Order = index, AddedAt = now, LastModifiedAt = now,
            })],
        };

        // Diğer kopyada 1.000 şarkı çöpe taşınmış.
        var trashed = songs.Take(1000).Select(song => song.Id).ToHashSet();
        var there = here with
        {
            Songs = [.. songs.Skip(1000)],
            SongArtists = [.. here.SongArtists.Where(item => !trashed.Contains(item.SongId))],
            PlaylistTracks = [.. here.PlaylistTracks.Where(item => !trashed.Contains(item.SongId))],
            Trash = [.. songs.Take(1000).Select((song, index) => new TrashedSong
            {
                Song = song, Artists = [here.SongArtists[index]], Playlists = [here.PlaylistTracks[index]], DeletedAt = now.AddDays(1),
            })],
        };
        var watch = Stopwatch.StartNew();

        var merged = AccountMerge.Merge(Content(here), Content(there), now.AddDays(2)).Content.Library;

        Assert.Equal((9000, 1000), (merged.Songs.Count, merged.Trash.Count));
        Assert.True(watch.ElapsedMilliseconds < TimedTests.Limit(5000), $"{watch.ElapsedMilliseconds} ms");

        AccountContent Content(LibraryData library) => new()
        {
            Library = library, Profile = new AccountProfile { Name = "Ada", CreatedAt = now, LastModifiedAt = now },
        };
    }
}
