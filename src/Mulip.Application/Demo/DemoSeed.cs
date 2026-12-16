using Mulip.Application.Library;
using Mulip.Core.Library;

namespace Mulip.Application.Demo;

/// <summary>
/// Uydurma örnek kayıtlar. İlk dördünün uygulamayla gelen bir melodisi vardır, diğerleri yalnız bilgi kaydıdır. "Gece Yolu" adlı iki şarkı ve "Kuzey Atölyesi" adlı
/// iki sanatçı, aynı adlı kayıtların UUID ile ayırt edildiğini göstermek için bilerek eklenmiştir.
/// </summary>
public static class DemoSeed
{
    /// <param name="media">Diske yazılmış melodiler, <see cref="DemoTrack.Name"/> ile eşleşir. Boşsa kayıtlar sessizdir.</param>
    public static LibraryData Create(DateTimeOffset now, IReadOnlyDictionary<string, DemoMediaFiles> media)
    {
        var lantern = NewArtist("Mavi Fener Topluluğu");
        var workshop = NewArtist("Kuzey Atölyesi");
        var otherWorkshop = NewArtist("Kuzey Atölyesi");
        var map = NewArtist("Sessiz Harita");
        var paper = NewArtist("Çınaraltı Kâğıtları");

        (string Title, string Duration, Artist Artist, string? Track)[] songs =
        [
            ("Gece Yolu", "3:42", lantern, "gece-yolu-1"),
            ("Gece Yolu", "4:15", map, "gece-yolu-2"),
            ("İlk Işık", "2:58", lantern, "ilk-isik"),
            ("Şehrin Şarkısı", "3:21", workshop, "sehrin-sarkisi"),
            ("Çağrı", "5:07", workshop, null),
            ("Rüzgâr Gülü", "3:33", otherWorkshop, null),
            ("Uzak İskele", "4:48", map, null),
            ("Kâğıttan Gemiler", "2:36", paper, null),
            ("Öğle Uykusu", "3:05", paper, null),
            ("Yağmurdan Sonra", "6:12", lantern, null),
            ("Uzun Gece Konseri", "1:04:30", workshop, null),
            ("Adsız Kayıt", "1:49", Artist.Unknown, null),
        ];

        // Listede yukarıdaki sırayla görünmeleri için her kayıt bir öncekinden bir dakika eskidir.
        var entries = songs.Select((entry, index) =>
        {
            SongDuration.TryParse(entry.Duration, out var duration);
            var files = entry.Track is null ? null : media.GetValueOrDefault(entry.Track);
            var addedAt = now.AddMinutes(-index);
            var song = new Song
            {
                Id = Guid.NewGuid(),
                Title = entry.Title,
                Duration = files?.Duration ?? duration,
                ArtworkId = files?.ArtworkId,
                AddedAt = addedAt,
                LastModifiedAt = addedAt,
            };
            return (Song: song, Media: files?.ToAsset(song.Id, addedAt), Relation: SongArtistRelation.CreatePrimary(song.Id, entry.Artist.Id, addedAt));
        }).ToList();

        var library = new LibraryData
        {
            Songs = [.. entries.Select(entry => entry.Song)],
            Media = [.. entries.Select(entry => entry.Media).OfType<MediaAsset>()],
            Artists = [Artist.Unknown, lantern, workshop, otherWorkshop, map, paper],
            SongArtists = [.. entries.Select(entry => entry.Relation)],
            Genres = GenreCatalog.All,
        };
        return Organize(library, [.. entries.Select(entry => entry.Song.Id)], lantern.Id, now);

        Artist NewArtist(string name) => new() { Id = Guid.NewGuid(), Name = name, LastModifiedAt = now };
    }

    /// <summary>Albüm, liste, favori ve profil örnekleri; uygulamanın kendi kurallarıyla kurulur.</summary>
    /// <param name="songs">Yukarıdaki sırayla şarkı kimlikleri.</param>
    private static LibraryData Organize(LibraryData library, IReadOnlyList<Guid> songs, Guid lantern, DateTimeOffset now)
    {
        var cover = library.Songs.First(song => song.Id == songs[2]).ArtworkId;
        var lights = new Album
        {
            Id = Guid.NewGuid(), Title = "Kuzey Işıkları", Description = "Gece yürüyüşleri için yazılmış üç parça.", ArtworkId = cover, LastModifiedAt = now,
        };
        var city = new Album { Id = Guid.NewGuid(), Title = "Şehir Defteri", LastModifiedAt = now };
        var evening = new Playlist
        {
            Id = Guid.NewGuid(), Name = "Akşam Listesi", Description = "Günün sonunda dinlenecekler.", CreatedAt = now, LastModifiedAt = now,
        };
        library = library with
        {
            Albums = [lights, city],
            Playlists = [evening],
            PlaylistTracks = [.. new[] { songs[1], songs[2], songs[3], songs[7] }.Select((song, index) => new PlaylistTrack
            {
                Id = Guid.NewGuid(), PlaylistId = evening.Id, SongId = song, Order = index + 1, AddedAt = now, LastModifiedAt = now,
            })],
            Artists = [.. library.Artists.Select(artist => artist.Id == lantern
                ? artist with
                {
                    Biography = "Uydurma bir topluluk. Mulip'in örnek verisi için kurgulandı.\n\nŞarkılarını gece yürüyüşlerinde yazdıkları söylenir.",
                    CountryCode = "TR",
                    BornOrFormedOn = Date("2015"),
                }
                : artist)],
        };

        library = Edit([songs[2], songs[0], songs[9]], new() { Album = new(Ref(lights.Id)), ReleaseDate = new(Date("2021-03")), Genres = [Genre("Indie"), Genre("Ambient")] });
        library = Edit([songs[3], songs[4]], new() { Album = new(Ref(city.Id)), ReleaseDate = new(Date("2023")), Genres = [Genre("Funk")] });
        library = Edit([songs[1]], new() { Guests = [Ref(lantern)], Genres = [Genre("Ambient")], ReleaseDate = new(Date("2019-11-08")) });
        library = FavoriteMarks.Set(library, LibraryEntity.Song, [songs[2], songs[1]], isFavorite: true, now);
        library = FavoriteMarks.Set(library, LibraryEntity.Artist, [lantern], isFavorite: true, now);
        return FavoriteMarks.Set(library, LibraryEntity.Album, [lights.Id], isFavorite: true, now);

        LibraryData Edit(IReadOnlyList<Guid> ids, SongChanges changes) => SongEditor.Apply(library, ids, changes, now);

        static ProfileRef Ref(Guid id) => new(id, "");

        static ProfileRef Genre(string name) => Ref(GenreCatalog.All.Single(genre => genre.Name == name).Id);

        static PartialDate? Date(string text) => PartialDate.TryParse(text, out var date) ? date : null;
    }
}

/// <summary>Demo alanına kopyalanmış bir melodi ve kapağı.</summary>
public sealed record DemoMediaFiles(DemoTrack Track, Guid AudioId, Guid ArtworkId, long SizeBytes)
{
    private const int SampleRate = 44100;

    public SongDuration Duration => new((int)Math.Round(Track.Frames / (double)SampleRate));

    public MediaAsset ToAsset(Guid songId, DateTimeOffset now)
    {
        var info = new AudioInfo { Codec = "flac", SampleRate = SampleRate, Channels = 2, BitDepth = 16, SizeBytes = SizeBytes };
        return new MediaAsset
        {
            Id = AudioId,
            SongId = songId,
            Source = info,
            Archive = info,
            Sha256 = Track.Sha256,
            IsBitExact = true,
            TrackGain = Track.TrackGain,
            TrackPeak = Track.TrackPeak,
            LastModifiedAt = now,
        };
    }
}
