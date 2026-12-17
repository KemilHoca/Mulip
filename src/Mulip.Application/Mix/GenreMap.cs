using Mulip.Core.Library;

namespace Mulip.Application.Mix;

/// <summary>
/// Yerleşik türlerin yakınlık haritası (0–1). Yazılmayan çiftler birbirine uzaktır. Değerler müzikal akrabalığa göre elle
/// seçildi; kullanıcı hepsini değiştirebilir.
/// </summary>
public static class GenreMap
{
    private static readonly (string Genre, string Others)[] Table =
    [
        ("Türk Halk Müziği", "Türk Sanat Müziği 0.5, Özgün Müzik 0.6, Anadolu Rock 0.6, Oyun Havası 0.6, Folk 0.5, İlahi 0.3, Arabesk 0.4"),
        ("Türk Sanat Müziği", "Fantezi 0.5, Arabesk 0.4, İlahi 0.3"),
        ("Arabesk", "Fantezi 0.8, Özgün Müzik 0.4, Türkçe Pop 0.3, Türkçe Rap 0.3"),
        ("Fantezi", "Türkçe Pop 0.5, Oyun Havası 0.4"),
        ("Özgün Müzik", "Anadolu Rock 0.5, Folk 0.4, Türkçe Pop 0.3"),
        ("Anadolu Rock", "Rock 0.6, Progresif Rock 0.5, Folk 0.4, Alternatif 0.4"),
        ("Türkçe Pop", "Pop 0.7, Disko 0.3, Elektronik 0.3"),
        ("Türkçe Rap", "Rap 0.8, Hip Hop 0.7, Trap 0.6"),
        ("Pop", "Disko 0.5, R&B 0.5, Elektronik 0.4, Synthwave 0.4, Indie 0.4, Latin 0.4, Soul 0.3, Rock 0.3"),
        ("Rock", "Alternatif 0.7, Hard Rock 0.8, Indie 0.6, Punk 0.6, Grunge 0.7, Progresif Rock 0.7, Metal 0.5, Blues 0.5, Folk 0.3, Country 0.3"),
        ("Alternatif", "Indie 0.8, Grunge 0.7, Punk 0.5"),
        ("Indie", "Folk 0.5, Lo-fi 0.4, Synthwave 0.3, Ambient 0.3"),
        ("Metal", "Hard Rock 0.8, Progresif Rock 0.5, Punk 0.4, Grunge 0.4"),
        ("Hard Rock", "Grunge 0.5, Punk 0.4, Blues 0.3, Progresif Rock 0.5"),
        ("Punk", "Grunge 0.6"),
        ("Progresif Rock", "Caz 0.3, Klasik 0.2"),
        ("Blues", "Caz 0.6, Soul 0.6, Country 0.4, Funk 0.4, R&B 0.4"),
        ("Caz", "Soul 0.5, Funk 0.5, Latin 0.4, Enstrümantal 0.4, Lo-fi 0.4, Klasik 0.3"),
        ("Soul", "Funk 0.8, R&B 0.8, Disko 0.5"),
        ("Funk", "Disko 0.7, R&B 0.5, Hip Hop 0.4"),
        ("R&B", "Hip Hop 0.6, Trap 0.3"),
        ("Hip Hop", "Rap 0.9, Trap 0.8, Lo-fi 0.5, Reggae 0.3"),
        ("Rap", "Trap 0.8"),
        ("Trap", "Dubstep 0.4"),
        ("Reggae", "Latin 0.4, Dünya Müziği 0.4"),
        ("Country", "Folk 0.6"),
        ("Folk", "Dünya Müziği 0.5"),
        ("Latin", "Dünya Müziği 0.5, Disko 0.3"),
        ("Disko", "House 0.6, Elektronik 0.4"),
        ("Elektronik", "House 0.8, Techno 0.8, Trance 0.7, Dubstep 0.6, Drum and Bass 0.6, Ambient 0.5, Synthwave 0.7, Lo-fi 0.4"),
        ("House", "Techno 0.7, Trance 0.6"),
        ("Techno", "Trance 0.6, Drum and Bass 0.4"),
        ("Dubstep", "Drum and Bass 0.7"),
        ("Ambient", "Lo-fi 0.6, Enstrümantal 0.5, Film Müziği 0.5, Klasik 0.3, Synthwave 0.3"),
        ("Lo-fi", "Enstrümantal 0.4"),
        ("Synthwave", "Film Müziği 0.3, Oyun Müziği 0.4"),
        ("Klasik", "Opera 0.8, Film Müziği 0.6, Enstrümantal 0.6"),
        ("Film Müziği", "Oyun Müziği 0.7, Enstrümantal 0.5, Opera 0.2"),
        ("Oyun Müziği", "Enstrümantal 0.4, Elektronik 0.3"),
        ("İlahi", "Enstrümantal 0.2"),
        ("Çocuk Şarkıları", "Oyun Müziği 0.3, Türkçe Pop 0.2, Enstrümantal 0.2"),
        ("Dünya Müziği", "Türk Halk Müziği 0.5, Oyun Havası 0.4, Enstrümantal 0.3"),
    ];

    private static readonly Dictionary<(Guid, Guid), double> Links = Build();

    public static double Between(Guid first, Guid second) => first == second ? 1 : Links.GetValueOrDefault(Key(first, second));

    /// <summary>Yönsüz çift; sırası önemli değildir.</summary>
    public static (Guid, Guid) Key(Guid first, Guid second) => first.CompareTo(second) < 0 ? (first, second) : (second, first);

    private static Dictionary<(Guid, Guid), double> Build()
    {
        var ids = GenreCatalog.All.ToDictionary(genre => genre.Name, genre => genre.Id);
        var links = new Dictionary<(Guid, Guid), double>();
        foreach (var (genre, others) in Table)
        {
            foreach (var other in others.Split(", "))
            {
                var space = other.LastIndexOf(' ');
                links[Key(ids[genre], ids[other[..space]])] = double.Parse(other[(space + 1)..], System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        return links;
    }
}
