namespace Mulip.Application.Library;

/// <summary>Formdan gelen, henüz doğrulanmamış şarkı bilgisi.</summary>
public sealed record SongDraft(string? Title, string? ArtistName, string? Duration)
{
    /// <summary>Kullanıcının seçtiği sanatçı profili. Aynı adda birden çok sanatçı varsa gereklidir.</summary>
    public Guid? ArtistId { get; init; }

    /// <summary>Aynı adlı bir sanatçı olsa bile yeni profil oluşturur.</summary>
    public bool CreateNewArtist { get; init; }

    /// <summary>Konuk, albüm, tür, tarih gibi isteğe bağlı bilgiler.</summary>
    public SongChanges Details { get; init; } = new();
}
