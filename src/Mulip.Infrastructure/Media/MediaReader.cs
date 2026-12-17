using ATL;
using Mulip.Application.Import;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;

namespace Mulip.Infrastructure.Media;

/// <summary>
/// Etiketleri ATL ile, teknik bilgiyi ve ham tarihi ffprobe ile okur. Etiketi bozuk dosya yine aktarılabilir;
/// okunamayan alanlar boş kalır.
/// </summary>
public sealed class MediaReader(FfmpegRunner ffmpeg) : IMediaReader
{
    /// <summary>ATL'nin tarihi yıldan türetirken uydurduğu "1 Ocak" yerine etiketteki yazım kullanılır.</summary>
    private static readonly string[] DateTags = ["date", "TDRC", "TDRL", "year", "TYER", "WM/Year", "originaldate"];

    private readonly AudioProbe _probe = new(ffmpeg);

    /// <summary>Başlık yoksa dosya adını kullanma kuralı burada uygulanır; ATL kendiliğinden doldurmasın.</summary>
    static MediaReader() => Settings.UseFileNameWhenNoTitle = false;

    public async Task<SourceMetadata> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(path))
        {
            throw new MediaException(ImportError.SourceMissing);
        }

        ProbedAudio audio;
        try
        {
            audio = await _probe.ProbeAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new MediaException(ImportError.SourceUnreadable, inner: exception);
        }

        var track = TryReadTrack(path);
        var title = Clean(track?.Title);
        return new SourceMetadata
        {
            Title = title.Length > 0 ? title : Path.GetFileNameWithoutExtension(path),
            Artists = Split(track?.Artist),
            Album = Clean(track?.Album),
            AlbumArtist = Clean(track?.AlbumArtist),
            Genres = Split(track?.Genre),
            ReleaseDate = ReadDate(audio.Tags),
            DiscNumber = Positive(track?.DiscNumber),
            TrackNumber = Positive(track?.TrackNumber),
            Description = Clean(track?.Comment, keepLines: true),
            AdditionalMetadata = ReadAdditional(track),
            HasArtwork = track?.EmbeddedPictures is { Count: > 0 },
            Duration = audio.Duration,
            Audio = audio.Info,
        };
    }

    public byte[]? ReadArtwork(string path)
    {
        var pictures = TryReadTrack(path)?.EmbeddedPictures;
        return (pictures?.FirstOrDefault(picture => picture.PicType == PictureInfo.PIC_TYPE.Front) ?? pictures?.FirstOrDefault())
            ?.PictureData;
    }

    public LyricsText? ReadLyrics(string path)
    {
        var all = TryReadTrack(path)?.Lyrics ?? [];
        if (all.FirstOrDefault(lyrics => lyrics.SynchronizedLyrics is { Count: > 0 }) is { } synced)
        {
            return new LyricsText(
                [.. synced.SynchronizedLyrics.Select(phrase => new LyricsLine(
                    TimeSpan.FromMilliseconds(Math.Max(0, phrase.TimestampStart)), Clean(phrase.Text)))],
                []);
        }

        // Düz söz alanına LRC yazan programlar vardır; zamanları varsa onlar da alınır.
        var text = all.Select(lyrics => Clean(lyrics.UnsynchronizedLyrics, keepLines: true)).FirstOrDefault(lyrics => lyrics.Length > 0);
        return text is null ? null : LrcFormat.Parse(text);
    }

    /// <summary>ATL bozuk etikette beklenmedik hatalar atabilir; hiçbiri içe aktarmayı durdurmamalıdır.</summary>
    private static Track? TryReadTrack(string path)
    {
        try
        {
            return new Track(path);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static PartialDate? ReadDate(IReadOnlyDictionary<string, string> tags)
    {
        foreach (var name in DateTags)
        {
            if (tags.TryGetValue(name, out var text) && PartialDate.TryParse(text, out var date))
            {
                return date;
            }
        }

        return null;
    }

    /// <summary>Modelde karşılığı olmayan etiketleri özgün adlarıyla saklar.</summary>
    internal static Dictionary<string, string> ReadAdditional(Track? track)
    {
        var additional = new Dictionary<string, string>();
        if (track is null)
        {
            return additional;
        }

        foreach (var (name, value) in track.AdditionalFields ?? new Dictionary<string, string>())
        {
            Add(name, value);
        }

        Add("ALBUMARTIST", track.AlbumArtist);
        Add("COMPOSER", track.Composer);
        Add("CONDUCTOR", track.Conductor);
        Add("LYRICIST", track.Lyricist);
        Add("PUBLISHER", track.Publisher);
        Add("COPYRIGHT", track.Copyright);
        Add("ORIGINALARTIST", track.OriginalArtist);
        Add("ORIGINALALBUM", track.OriginalAlbum);
        Add("ISRC", track.ISRC);
        Add("LANGUAGE", track.Language);
        Add("BPM", track.BPM > 0 ? FormattableString.Invariant($"{track.BPM}") : null);
        return additional;

        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(value))
            {
                additional.TryAdd(name, value);
            }
        }
    }

    /// <summary>Yalnız etiketin kendi çoklu değer ayırıcısı bölünür; "A &amp; B" gibi adlar tahminle ayrılmaz.</summary>
    private static List<string> Split(string? value) =>
    [
        .. (value ?? "").Split([Settings.DisplayValueSeparator, '\0'], StringSplitOptions.TrimEntries)
            .Select(part => Clean(part))
            .Where(part => part.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase),
    ];

    private static string Clean(string? value, bool keepLines = false) => new string(
        [.. (value ?? "").Where(character => !char.IsControl(character) || (keepLines && character is '\n' or '\t'))]).Trim();

    private static int? Positive(int? value) => value > 0 ? value : null;
}
