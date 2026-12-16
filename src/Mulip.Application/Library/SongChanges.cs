using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <summary>Seçilmiş bir sanatçı, albüm veya tür. <paramref name="Id"/> boşsa bu adla yeni profil oluşturulur.</summary>
public sealed record ProfileRef(Guid? Id, string Name);

/// <summary>"Değiştirme" ile "boşalt" seçeneklerini ayırır: değer boşsa alan temizlenir.</summary>
public sealed record NewValue<T>(T? Value);

/// <summary>Bir veya çok şarkıya uygulanan değişiklik. <c>null</c> bırakılan alan hiçbir şarkıda değişmez (Belge 01 §6.2).</summary>
public sealed record SongChanges
{
    public ProfileRef? PrimaryArtist { get; init; }

    public IReadOnlyList<ProfileRef>? Guests { get; init; }

    public NewValue<ProfileRef>? Album { get; init; }

    public IReadOnlyList<ProfileRef>? Genres { get; init; }

    public NewValue<PartialDate?>? ReleaseDate { get; init; }

    public string? Description { get; init; }

    public string? Notes { get; init; }

    public bool? IsFavorite { get; init; }

    /// <summary>Yalnız tek şarkıda kullanılır; eski kapak Çöp Kutusu'na gider.</summary>
    public NewValue<Guid?>? Artwork { get; init; }

    public bool IsEmpty => this == new SongChanges();
}

public sealed record ArtistDraft(string? Name)
{
    public string Biography { get; init; } = "";

    public string BornOrFormedOn { get; init; } = "";

    public string? CountryCode { get; init; }

    public string Notes { get; init; } = "";

    public IReadOnlyList<ProfileRef> Genres { get; init; } = [];
}

/// <summary>Albüm veya çalma listesi formu.</summary>
public sealed record CollectionDraft(string? Name)
{
    public string Description { get; init; } = "";

    /// <summary>Boşsa kapak değişmez; değeri boşsa kapak kaldırılır.</summary>
    public NewValue<Guid?>? Artwork { get; init; }
}
