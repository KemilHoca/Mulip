namespace Mulip.Core.Library;

/// <summary>
/// Şarkı sözünün bir sürümü (orijinal, çeviri, sansürlü vb.). Metni ayrı dosyadadır; her kayıt yeni dosya yazdığı
/// için eski metin geri alınabilir.
/// </summary>
public sealed record LyricsVersion
{
    public required Guid Id { get; init; }

    public required Guid SongId { get; init; }

    /// <summary>Boşsa ekranda "Orijinal" görünür.</summary>
    public string Name { get; init; } = "";

    /// <summary>Kullanıcının yazdığı dil adı; bilinmiyorsa boştur.</summary>
    public string Language { get; init; } = "";

    public string Description { get; init; } = "";

    /// <summary>Metin dosyasının kimliği.</summary>
    public required Guid TextId { get; init; }

    public bool IsSynced { get; init; }

    public bool IsActive { get; init; }

    public required int Order { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
