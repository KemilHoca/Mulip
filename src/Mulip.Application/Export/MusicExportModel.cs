using Mulip.Application.Import;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;

namespace Mulip.Application.Export;

public enum MusicFormat
{
    Mp3,
    Wav,
    Flac,
    M4a,
    Ogg,
    Wma,
}

/// <summary>Dosyaya yazılan bilgiler; raporda yazılamayanlar bu adlarla belirtilir.</summary>
public enum ExportField
{
    Title,
    Artists,
    Album,
    Genres,
    ReleaseDate,
    DiscNumber,
    TrackNumber,
    Description,
    Lyrics,

    /// <summary>Söz yazıldı, satır zamanları yazılamadı.</summary>
    LyricsTiming,
    Artwork,

    /// <summary>Kişisel not; ses dosyalarında karşılığı olan bir alan yoktur.</summary>
    Notes,

    /// <summary>İçe aktarırken korunan diğer etiketler.</summary>
    Additional,
}

public sealed record SongTags
{
    public required string Title { get; init; }

    /// <summary>İlki birincil sanatçı, kalanı konuklar.</summary>
    public IReadOnlyList<string> Artists { get; init; } = [];

    public string Album { get; init; } = "";

    public IReadOnlyList<string> Genres { get; init; } = [];

    public PartialDate? ReleaseDate { get; init; }

    public int? DiscNumber { get; init; }

    public int? TrackNumber { get; init; }

    public string Description { get; init; } = "";

    public string Notes { get; init; } = "";

    public LyricsText? Lyrics { get; init; }

    /// <summary>JPG.</summary>
    public byte[]? Artwork { get; init; }

    public IReadOnlyDictionary<string, string> Additional { get; init; } = new Dictionary<string, string>();
}

public interface IAudioExporter
{
    /// <summary>Mulip'in kopyasını istenen biçime çevirir ve etiketleri yazar. Kaynak dosya değişmez.</summary>
    /// <param name="target">Henüz bulunmayan dosya; uzantısı biçime uygun olmalıdır.</param>
    /// <returns>Dosyadan geri okunduğunda bulunmayan, yani biçimin saklayamadığı alanlar.</returns>
    /// <exception cref="MediaException">Dönüştürülemedi; <paramref name="target"/> kullanılmamalıdır.</exception>
    Task<IReadOnlyList<ExportField>> ExportAsync(
        MediaInput source, string target, MusicFormat format, SongTags tags, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}

public enum MusicExportError
{
    None,
    Cancelled,

    /// <summary>Hiçbir şarkı aktarılamadı; dosya oluşturulmadı.</summary>
    NothingExported,
    NotEnoughSpace,
    StorageFailed,

    /// <summary>Seçilen yer hesabın kendi klasörünün içinde; oraya şifresiz dosya konmaz.</summary>
    InsideAccount,
}

/// <param name="Error">Boşsa şarkının müzik dosyası yoktur.</param>
public sealed record MusicExportFailure(string Title, string Artist, ImportError? Error);

public sealed record MissingTags(string Title, string Artist, IReadOnlyList<ExportField> Fields);

public sealed record MusicExportReport
{
    public required DateTimeOffset At { get; init; }

    public required MusicFormat Format { get; init; }

    public required int Selected { get; init; }

    public required int Succeeded { get; init; }

    public required IReadOnlyList<MusicExportFailure> Failures { get; init; }

    public required IReadOnlyList<MissingTags> MissingTags { get; init; }

    /// <summary>Aktarılan şarkıların toplam çalma süresi.</summary>
    public required TimeSpan Music { get; init; }

    /// <summary>İşlemin sürdüğü zaman.</summary>
    public required TimeSpan Elapsed { get; init; }
}

public sealed record MusicExportResult(MusicExportError Error, MusicExportReport? Report = null)
{
    public bool Succeeded => Error == MusicExportError.None;
}
