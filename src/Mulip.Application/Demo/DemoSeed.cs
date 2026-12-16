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

        return new LibraryData
        {
            Songs = [.. entries.Select(entry => entry.Song)],
            Media = [.. entries.Select(entry => entry.Media).OfType<MediaAsset>()],
            Artists = [Artist.Unknown, lantern, workshop, otherWorkshop, map, paper],
            SongArtists = [.. entries.Select(entry => entry.Relation)],
        };

        Artist NewArtist(string name) => new() { Id = Guid.NewGuid(), Name = name, LastModifiedAt = now };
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
