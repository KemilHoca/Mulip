namespace Mulip.Core.Library;

/// <summary>Yerleşik türler: sabittir, silinemez ve bütün kütüphanelerde aynı kimliği taşır.</summary>
public static class GenreCatalog
{
    private static readonly (string Name, string EnglishName)[] Names =
    [
        ("Türk Halk Müziği", "Turkish Folk"),
        ("Türk Sanat Müziği", "Turkish Classical"),
        ("Arabesk", "Arabesque"),
        ("Fantezi", "Turkish Fantasy"),
        ("Özgün Müzik", "Turkish Protest"),
        ("Anadolu Rock", "Anatolian Rock"),
        ("Türkçe Pop", "Turkish Pop"),
        ("Türkçe Rap", "Turkish Rap"),
        ("Oyun Havası", "Turkish Dance"),
        ("İlahi", "Hymn"),
        ("Pop", "Pop"),
        ("Rock", "Rock"),
        ("Alternatif", "Alternative"),
        ("Indie", "Indie"),
        ("Metal", "Metal"),
        ("Hard Rock", "Hard Rock"),
        ("Punk", "Punk"),
        ("Grunge", "Grunge"),
        ("Progresif Rock", "Progressive Rock"),
        ("Blues", "Blues"),
        ("Caz", "Jazz"),
        ("Soul", "Soul"),
        ("Funk", "Funk"),
        ("R&B", "R&B"),
        ("Hip Hop", "Hip Hop"),
        ("Rap", "Rap"),
        ("Trap", "Trap"),
        ("Reggae", "Reggae"),
        ("Country", "Country"),
        ("Folk", "Folk"),
        ("Latin", "Latin"),
        ("Disko", "Disco"),
        ("Elektronik", "Electronic"),
        ("House", "House"),
        ("Techno", "Techno"),
        ("Trance", "Trance"),
        ("Dubstep", "Dubstep"),
        ("Drum and Bass", "Drum and Bass"),
        ("Ambient", "Ambient"),
        ("Lo-fi", "Lo-fi"),
        ("Synthwave", "Synthwave"),
        ("Klasik", "Classical"),
        ("Opera", "Opera"),
        ("Film Müziği", "Soundtrack"),
        ("Oyun Müziği", "Video Game Music"),
        ("Çocuk Şarkıları", "Children's Music"),
        ("Enstrümantal", "Instrumental"),
        ("Dünya Müziği", "World Music"),
    ];

    private static readonly HashSet<Guid> Ids = [.. Names.Select((_, index) => IdAt(index))];

    /// <summary>Listeye yalnız sondan ekleme yapılır; sıra değişirse kimlikler başka türe kayar.</summary>
    public static IReadOnlyList<Genre> All { get; } =
    [
        .. Names.Select((genre, index) => new Genre
        {
            Id = IdAt(index),
            Name = genre.Name,
            EnglishName = genre.EnglishName,
            LastModifiedAt = DateTimeOffset.UnixEpoch,
        }),
    ];

    public static bool Contains(Guid genreId) => Ids.Contains(genreId);

    private static Guid IdAt(int index) => new($"b7e0c1de-0000-4000-8000-{index + 1:000000000000}");
}
