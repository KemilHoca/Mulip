using Mulip.Core.Library;

namespace Mulip.Application.Demo;

/// <summary>
/// Uydurma örnek kayıtlar; ses dosyası içermez. "Gece Yolu" adlı iki şarkı ve "Kuzey Atölyesi" adlı
/// iki sanatçı, aynı adlı kayıtların UUID ile ayırt edildiğini göstermek için bilerek eklenmiştir.
/// </summary>
public static class DemoSeed
{
    public static LibraryData Create(DateTimeOffset now)
    {
        var lantern = NewArtist("Mavi Fener Topluluğu");
        var workshop = NewArtist("Kuzey Atölyesi");
        var otherWorkshop = NewArtist("Kuzey Atölyesi");
        var map = NewArtist("Sessiz Harita");
        var paper = NewArtist("Çınaraltı Kâğıtları");

        (string Title, string Duration, Artist Artist)[] songs =
        [
            ("Gece Yolu", "3:42", lantern),
            ("Gece Yolu", "4:15", map),
            ("İlk Işık", "2:58", lantern),
            ("Şehrin Şarkısı", "3:21", workshop),
            ("Çağrı", "5:07", workshop),
            ("Rüzgâr Gülü", "3:33", otherWorkshop),
            ("Uzak İskele", "4:48", map),
            ("Kâğıttan Gemiler", "2:36", paper),
            ("Öğle Uykusu", "3:05", paper),
            ("Yağmurdan Sonra", "6:12", lantern),
            ("Uzun Gece Konseri", "1:04:30", workshop),
            ("Adsız Kayıt", "1:49", Artist.Unknown),
        ];

        // Listede yukarıdaki sırayla görünmeleri için her kayıt bir öncekinden bir dakika eskidir.
        var entries = songs.Select((entry, index) =>
        {
            SongDuration.TryParse(entry.Duration, out var duration);
            var addedAt = now.AddMinutes(-index);
            var song = new Song
            {
                Id = Guid.NewGuid(),
                Title = entry.Title,
                Duration = duration,
                AddedAt = addedAt,
                LastModifiedAt = addedAt,
            };
            return (Song: song, Relation: SongArtistRelation.CreatePrimary(song.Id, entry.Artist.Id, addedAt));
        }).ToList();

        return new LibraryData
        {
            Songs = [.. entries.Select(entry => entry.Song)],
            Artists = [Artist.Unknown, lantern, workshop, otherWorkshop, map, paper],
            SongArtists = [.. entries.Select(entry => entry.Relation)],
        };

        Artist NewArtist(string name) => new() { Id = Guid.NewGuid(), Name = name, LastModifiedAt = now };
    }
}
