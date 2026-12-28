using ATL;
using Mulip.Application.Export;
using Mulip.Application.Import;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;
using Mulip.Infrastructure.Audio;

namespace Mulip.Infrastructure.Media;

/// <summary>Mulip'in kopyasını dışa aktarma biçimlerine çevirir. Kopya zaten istenen biçimdeyse yeniden kodlanmaz.</summary>
public sealed class AudioExporter(FfmpegRunner ffmpeg) : IAudioExporter
{
    private readonly AudioProbe _probe = new(ffmpeg);

    static AudioExporter() => AtlDefaults.Apply();

    public async Task<IReadOnlyList<ExportField>> ExportAsync(
        MediaInput source, string target, MusicFormat format, SongTags tags, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        if (CopiedFormatOf(source) == format)
        {
            await CopyAsync(source, target, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            var probed = await _probe.ProbeAsync(source, cancellationToken).ConfigureAwait(false);

            // Mulip'in AAC kopyası parçalıdır; ses aynı kalır, dosya her programın açabildiği sıradan M4A olur.
            var encoding = format == MusicFormat.M4a && probed.Info.Codec == "aac"
                ? ["-c:a", "copy", "-movflags", "+faststart", "-f", "ipod"]
                : Encoding(format, probed.Info);
            await RunAsync(
                ["-nostdin", "-hide_banner", "-v", "error", "-n", "-progress", "pipe:1", "-nostats",
                    .. FfmpegRunner.Input(source, FfmpegRunner.AudioFormats),
                    "-map", "0:a:0", "-map_metadata", "-1",

                    // FFmpeg kendi adını yazmaz; WAV'da bu etiket, ATL'nin zengin etiket eklemesini engelliyordu.
                    "-fflags", "+bitexact", "-flags:a", "+bitexact", .. TailOf(source), .. encoding, $"file:{target}"],
                source,
                position => progress?.Report(probed.Duration > TimeSpan.Zero ? Math.Clamp(position / probed.Duration, 0, 1) : 0),
                cancellationToken).ConfigureAwait(false);
        }

        var missing = await Task.Run(() => Write(target, format, tags), cancellationToken).ConfigureAwait(false);

        // ATL, WMA'ya kendi yazdığı kapağı geri okuyamıyor; başka programlar okuyor. Yazılıp yazılmadığına FFmpeg ile bakılır.
        if (missing.Contains(ExportField.Artwork) && await HasArtworkAsync(target, tags.Artwork!, cancellationToken).ConfigureAwait(false))
        {
            missing.Remove(ExportField.Artwork);
        }

        return missing;
    }

    private static string[] TailOf(MediaInput source) => Mp3Audio.TailFilter(source).TrimEnd(',') is { Length: > 0 } filter ? ["-af", filter] : [];

    private async Task<bool> HasArtworkAsync(string path, byte[] artwork, CancellationToken cancellationToken)
    {
        var copy = $"{path}.jpg";
        try
        {
            await RunAsync(
                ["-nostdin", "-hide_banner", "-v", "error", "-n", "-progress", "pipe:1", "-nostats",
                    .. FfmpegRunner.Input(path, FfmpegRunner.AudioFormats),
                    "-map", "0:v:0", "-c:v", "copy", "-frames:v", "1", "-update", "1", "-f", "image2", $"file:{copy}"],
                MediaInput.File(path),
                _ => { }, cancellationToken).ConfigureAwait(false);
            return (await File.ReadAllBytesAsync(copy, cancellationToken).ConfigureAwait(false)).AsSpan().SequenceEqual(artwork);
        }
        catch (Exception exception) when (exception is MediaException or IOException)
        {
            return false;
        }
        finally
        {
            await WorkFile.DeleteAsync(copy, "music-export").ConfigureAwait(false);
        }
    }

    private async Task RunAsync(
        IEnumerable<string> arguments, MediaInput source, Action<TimeSpan> onProgress, CancellationToken cancellationToken)
    {
        try
        {
            await ffmpeg.RunAsync("ffmpeg", arguments, source, onProgress, cancellationToken).ConfigureAwait(false);
        }
        catch (MediaException exception) when (exception.Message.Contains("No space left", StringComparison.OrdinalIgnoreCase))
        {
            throw new MediaException(ImportError.NotEnoughSpace, inner: exception);
        }
    }

    private static MusicFormat? CopiedFormatOf(MediaInput source) => source.Extension switch
    {
        ArchiveFormat.Flac => MusicFormat.Flac,
        ArchiveFormat.Mp3 => MusicFormat.Mp3,
        _ => null,
    };

    private static string[] Encoding(MusicFormat format, AudioInfo audio) => format switch
    {
        MusicFormat.Flac => ["-c:a", "flac", "-sample_fmt", "s16", "-f", "flac"],
        MusicFormat.Mp3 => ["-c:a", "libmp3lame", "-b:a", "320k", "-f", "mp3"],
        MusicFormat.Wav => ["-c:a", audio.BitDepth > 16 ? "pcm_s24le" : "pcm_s16le", "-f", "wav"],
        MusicFormat.M4a => ["-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", "-f", "ipod"],
        MusicFormat.Ogg => ["-c:a", "libvorbis", "-q:a", "9", "-f", "ogg"],

        // Windows Media Audio en çok stereo ve 48 kHz destekler.
        MusicFormat.Wma => ["-c:a", "wmav2", "-b:a", "192k", "-ac", "2", "-ar", $"{Math.Min(48000, audio.SampleRate)}", "-f", "asf"],
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    private static async Task CopyAsync(MediaInput source, string target, CancellationToken cancellationToken)
    {
        await using var input = Read(source.Open);
        await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20, useAsync: true);
        var buffer = new byte[1 << 20];
        while (Read(() => input.Read(buffer)) is var count and > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
        }

        // Okunamayan şarkı yalnız kendisi başarısız olur; hedefe yazılamaması ise bütün işi durdurur.
        static T Read<T>(Func<T> action)
        {
            try
            {
                return action();
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                throw new MediaException(ImportError.SourceUnreadable, inner: exception);
            }
        }
    }

    private static List<ExportField> Write(string path, MusicFormat format, SongTags tags)
    {
        try
        {
            var track = new Track(path)
            {
                Title = tags.Title,
                Artist = string.Join(Settings.DisplayValueSeparator, tags.Artists),
                Album = tags.Album,
                Genre = string.Join(Settings.DisplayValueSeparator, tags.Genres),
                Comment = tags.Description,
                DiscNumber = tags.DiscNumber,
                TrackNumber = tags.TrackNumber,
            };
            if (tags.ReleaseDate is { } date)
            {
                // Yalnız yıl biliniyorsa ay ve gün uydurulmaz.
                if (date is { Month: { } month, Day: { } day })
                {
                    track.Date = new DateTime(date.Year, month, day, 0, 0, 0, DateTimeKind.Utc);
                }
                else
                {
                    track.Year = date.Year;
                }
            }

            foreach (var (name, value) in tags.Additional)
            {
                WriteAdditional(track, name, value);
            }

            if (tags.Artwork is { } artwork)
            {
                track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(artwork, PictureInfo.PIC_TYPE.Front));
            }

            if (tags.Lyrics is { IsEmpty: false } lyrics)
            {
                track.Lyrics.Add(ToAtl(lyrics));
            }

            if (!track.Save())
            {
                throw new MediaException(ImportError.StorageFailed);
            }

            if (format == MusicFormat.Wav)
            {
                WavChunks.MoveTagsAfterAudio(path);
            }
            else if (format == MusicFormat.Wma)
            {
                AsfHeader.UpdateFileSize(path);
            }

            return FindMissing(new Track(path), tags);
        }
        catch (Exception exception) when (exception is not (MediaException or OutOfMemoryException))
        {
            throw new MediaException(ImportError.StorageFailed, "Etiketler yazılamadı.", exception);
        }
    }

    private static LyricsInfo ToAtl(LyricsText lyrics)
    {
        var info = new LyricsInfo { ContentType = LyricsInfo.LyricsType.LYRICS };
        if (lyrics.IsSynced)
        {
            foreach (var line in lyrics.Lines.Where(line => line.Start is not null))
            {
                info.SynchronizedLyrics.Add(new LyricsInfo.LyricsPhrase((int)line.Start!.Value.TotalMilliseconds, line.DisplayText));
            }
        }
        else
        {
            info.UnsynchronizedLyrics = lyrics.ToPlainText();
        }

        return info;
    }

    /// <summary><see cref="MediaReader"/> bu adları ATL'nin kendi alanlarından üretir; geri yazarken de oraya gider.</summary>
    private static void WriteAdditional(Track track, string name, string value)
    {
        switch (name)
        {
            case "ALBUMARTIST": track.AlbumArtist = value; break;
            case "COMPOSER": track.Composer = value; break;
            case "CONDUCTOR": track.Conductor = value; break;
            case "LYRICIST": track.Lyricist = value; break;
            case "PUBLISHER": track.Publisher = value; break;
            case "COPYRIGHT": track.Copyright = value; break;
            case "ORIGINALARTIST": track.OriginalArtist = value; break;
            case "ORIGINALALBUM": track.OriginalAlbum = value; break;
            case "ISRC": track.ISRC = value; break;
            case "LANGUAGE": track.Language = value; break;
            case "BPM" when float.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out var bpm): track.BPM = bpm; break;
            default: track.AdditionalFields[name] = value; break;
        }
    }

    /// <summary>Desteklenen alanlar varsayılmaz: dosya yeniden okunur ve eksikler bulunur.</summary>
    private static List<ExportField> FindMissing(Track written, SongTags tags)
    {
        var missing = new List<ExportField>();
        Check(ExportField.Title, true, written.Title == tags.Title);
        Check(ExportField.Artists, tags.Artists.Count > 0, SameValues(written.Artist, tags.Artists));
        Check(ExportField.Album, tags.Album.Length > 0, written.Album == tags.Album);
        Check(ExportField.Genres, tags.Genres.Count > 0, SameValues(written.Genre, tags.Genres));
        Check(ExportField.ReleaseDate, tags.ReleaseDate is not null, tags.ReleaseDate is { } date && written.Year == date.Year
            && (date.Day is null ? date.Month is null : written.Date?.Month == date.Month && written.Date?.Day == date.Day));
        Check(ExportField.DiscNumber, tags.DiscNumber is not null, written.DiscNumber == tags.DiscNumber);
        Check(ExportField.TrackNumber, tags.TrackNumber is not null, written.TrackNumber == tags.TrackNumber);
        Check(ExportField.Description, tags.Description.Length > 0, SameText(written.Comment, tags.Description));
        Check(ExportField.Artwork, tags.Artwork is not null, written.EmbeddedPictures.Any(picture => picture.PictureData.SequenceEqual(tags.Artwork!)));
        if (tags.Lyrics is { IsEmpty: false } lyrics)
        {
            var hasTimes = written.Lyrics.Any(item => item.SynchronizedLyrics.Count > 0);
            var hasText = hasTimes || written.Lyrics.Any(item => !string.IsNullOrWhiteSpace(item.UnsynchronizedLyrics));
            Check(ExportField.Lyrics, true, hasText);
            Check(ExportField.LyricsTiming, lyrics.IsSynced && hasText, hasTimes || written.Lyrics.Any(item => LrcFormat.Parse(item.UnsynchronizedLyrics).IsSynced));
        }

        Check(ExportField.Notes, tags.Notes.Length > 0, false);
        var other = MediaReader.ReadAdditional(written);
        Check(ExportField.Additional, tags.Additional.Count > 0, tags.Additional.All(pair => other.TryGetValue(pair.Key, out var value) && SameText(value, pair.Value)));
        return missing;

        void Check(ExportField field, bool isExpected, bool isWritten)
        {
            if (isExpected && !isWritten)
            {
                missing.Add(field);
            }
        }
    }

    private static bool SameValues(string written, IReadOnlyList<string> values) =>
        written.Split([Settings.DisplayValueSeparator, '\0'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).SequenceEqual(values.Select(value => value.Trim()));

    private static bool SameText(string? first, string second) =>
        (first ?? "").ReplaceLineEndings("\n").Trim() == second.ReplaceLineEndings("\n").Trim();
}
