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

    /// <summary>
    /// Müzik dosyalarında aynı tür için kullanılan başka adlar. Yalnız gerçekten aynı anlama gelenler yazılır; "Indie Pop" gibi
    /// daha dar bir tür kendi adıyla kalır.
    /// </summary>
    private static readonly (string Name, string[] Others)[] OtherNames =
    [
        ("Türk Halk Müziği", ["THM", "Halk Müziği", "Türkü", "Türküler", "Turkish Folk Music"]),
        ("Türk Sanat Müziği", ["TSM", "Sanat Müziği", "Klasik Türk Müziği", "Turkish Art Music", "Turkish Classical Music", "Ottoman Classical"]),
        ("Arabesk", ["Arabesk Müzik", "Turkish Arabesque"]),
        ("Fantezi", ["Fantezi Müzik"]),
        ("Özgün Müzik", ["Özgün"]),
        ("Anadolu Rock", ["Anadolu Pop", "Anatolian Pop", "Turkish Psychedelic"]),
        ("Türkçe Pop", ["Türk Pop", "Türk Pop Müziği", "Turkish Pop Music"]),
        ("Türkçe Rap", ["Türk Rap", "Turkish Hip Hop", "Türkçe Hip Hop"]),
        ("Oyun Havası", ["Oyun Havaları"]),
        ("İlahi", ["İlahiler", "Hymns"]),
        ("Pop", ["Pop Music", "Pop Müzik"]),
        ("Rock", ["Rock Music", "Rock Müzik", "Rock and Roll", "Rock & Roll", "Rock'n'Roll"]),
        ("Alternatif", ["Alternative Rock", "Alternatif Rock", "Alt Rock", "Alternatif Müzik"]),
        ("Indie", ["Independent", "Bağımsız"]),
        ("Metal", ["Heavy Metal", "Metal Music"]),
        ("Punk", ["Punk Rock"]),
        ("Progresif Rock", ["Prog Rock", "Progressive", "Progresif"]),
        ("Caz", ["Jazz Music", "Caz Müziği"]),
        ("Soul", ["Soul Music"]),
        ("R&B", ["R and B", "R'n'B", "Rhythm and Blues", "Rhythm & Blues", "Contemporary R&B", "R&B/Soul"]),
        ("Hip Hop", ["Hip Hop/Rap", "Rap/Hip Hop", "Rap and Hip Hop", "Hip Hop Music"]),
        ("Rap", ["Rap Music", "Rap Müzik"]),
        ("Reggae", ["Reggae Music"]),
        ("Country", ["Country Music"]),
        ("Folk", ["Folk Music", "Folk Müzik"]),
        ("Latin", ["Latin Music", "Latin Müzik", "Latino"]),
        ("Disko", ["Disco Music"]),
        ("Elektronik", ["Electronica", "Electronic Music", "Elektronik Müzik", "Electronic Dance Music", "EDM", "Electro"]),
        ("House", ["House Music"]),
        ("Techno", ["Tekno"]),
        ("Drum and Bass", ["Drum & Bass", "Drum'n'Bass", "D&B", "DnB"]),
        ("Ambient", ["Ambiyans", "Ambient Music"]),
        ("Lo-fi", ["Low Fidelity", "Lo-fi Hip Hop", "Lo-fi Beats", "Chillhop"]),
        ("Synthwave", ["Synth Wave", "Retrowave"]),
        ("Klasik", ["Classical Music", "Klasik Müzik", "Klasik Batı Müziği"]),
        ("Film Müziği", ["Soundtracks", "OST", "Original Soundtrack", "Film Score", "Movie Soundtrack", "Film Müzikleri"]),
        ("Oyun Müziği", ["Game", "Game Music", "Game Soundtrack", "Video Game Soundtrack", "Oyun Müzikleri"]),
        ("Çocuk Şarkıları", ["Çocuk", "Çocuk Müziği", "Çocuk Şarkısı", "Children", "Children's", "Kids", "Kids Music"]),
        ("Enstrümantal", ["Enstrümental", "Enstrumantal", "Instrumental Music", "Sözsüz"]),
        ("Dünya Müziği", ["World", "Dünya", "Etnik", "Ethnic"]),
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

    /// <summary>Yerleşik türlerin başka adları ve karşılık geldikleri tür.</summary>
    public static IReadOnlyList<(string OtherName, string Name)> Synonyms { get; } =
        [.. OtherNames.SelectMany(genre => genre.Others.Select(other => (other, genre.Name)))];

    public static bool Contains(Guid genreId) => Ids.Contains(genreId);

    private static Guid IdAt(int index) => new($"b7e0c1de-0000-4000-8000-{index + 1:000000000000}");
}
