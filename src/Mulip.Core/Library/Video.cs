namespace Mulip.Core.Library;

/// <summary>Kütüphanedeki video. Dosya tektir; birden çok şarkıya bağlanabilir.</summary>
public sealed record Video
{
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    public string Description { get; init; } = "";

    /// <summary>Listede gösterilen kare; alınamadıysa boştur.</summary>
    public Guid? PosterId { get; init; }

    public required VideoInfo Info { get; init; }

    public required DateTimeOffset AddedAt { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}

/// <summary>Videonun bir şarkıyla bağı. Not yalnız bu şarkıya aittir; içindeki zamanlar tıklanabilir.</summary>
public sealed record SongVideo
{
    public required Guid Id { get; init; }

    public required Guid SongId { get; init; }

    public required Guid VideoId { get; init; }

    public string Note { get; init; } = "";

    public required int Order { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}

/// <summary>Tam ekran oynatıcıda dönen kısa, sessiz video. Dosyanın adı bu kaydın kimliğidir.</summary>
public sealed record SongCanvas
{
    public const int MaxPerSong = 3;

    public static readonly TimeSpan MinLength = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan MaxLength = TimeSpan.FromSeconds(10);

    public required Guid Id { get; init; }

    public required Guid SongId { get; init; }

    public required VideoInfo Info { get; init; }

    public bool IsActive { get; init; }

    public required int Order { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
