using System.IO.Compression;
using System.Text;
using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Lyrics;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;

namespace Mulip.Application.Export;

/// <summary>
/// Müziği dışa aktarır (Belge 01 §16): tek şarkı ses dosyası, birden çok şarkı ZIP ve rapor. Seçilen ad, ancak bütün iş
/// bitince ortaya çıkar.
/// </summary>
public sealed class MusicExportService(IWorkspace workspace, LibraryService library, IAudioExporter exporter, TimeProvider clock)
{
    private const int MaxParallelJobs = 2;
    private const string MusicFolder = "Müzik";
    private const string ReportName = "Dışa_Aktarma_Raporu.txt";

    private readonly CancellationTokenSource _stop = new();
    private Task _running = Task.CompletedTask;

    /// <summary>Gerçek hesaplarda müzik dosyası olmadığı için kullanılamaz.</summary>
    public bool IsAvailable => workspace.Media is not null;

    public static string ExtensionOf(MusicFormat format) => $".{format.ToString().ToLowerInvariant()}";

    /// <summary>Tek şarkının önerilen dosya adı (uzantısız).</summary>
    public string NameOf(Guid songId) => ExportNames.Clean(library.Current.NameOf(songId) ?? "");

    /// <summary>Uygulama kapanırken süren işi durdurur ve geçici dosyaların silinmesini bekler.</summary>
    public void Stop()
    {
        _stop.Cancel();
        _running.Wait(TimeSpan.FromSeconds(10));
    }

    /// <param name="isArchive"><c>true</c> ise ZIP, değilse tek ses dosyası.</param>
    /// <param name="unknownArtist">Sanatçısı belirtilmeyen şarkıların klasörü, kullanıcının dilinde.</param>
    /// <param name="describe">Raporu kullanıcının dilinde yazar.</param>
    /// <param name="progress">0 ile 1 arası.</param>
    public async Task<MusicExportResult> ExportAsync(
        IReadOnlyList<Guid> songIds, MusicFormat format, string path, bool isArchive, string unknownArtist, Func<MusicExportReport, string> describe,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        // Aynı klasördeki geçici dosya, sonunda tek adımda adını alır; yarım dosya bitmiş gibi görünmez.
        var work = new WorkFiles(path);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stop.Token);
        var running = Task.Run(async () =>
        {
            var finished = await RunAsync(songIds, format, path, isArchive, unknownArtist, describe, work, progress, linked.Token).ConfigureAwait(false);
            work.Delete();
            return finished;
        }, CancellationToken.None);
        _running = running;
        var result = await running;
        if (result.Error != MusicExportError.Cancelled)
        {
            await library.LogAsync(OperationKinds.ExportMusic, result.Succeeded, result.Report?.Succeeded ?? 0);
        }

        return result;
    }

    private async Task<MusicExportResult> RunAsync(
        IReadOnlyList<Guid> songIds, MusicFormat format, string path, bool isArchive, string unknownArtist, Func<MusicExportReport, string> describe,
        WorkFiles work, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var (startedAt, stopwatch) = (clock.GetLocalNow(), clock.GetTimestamp());
        var (failures, missing, music, succeeded) = (new List<MusicExportFailure>(), new List<MissingTags>(), TimeSpan.Zero, 0);
        var done = new double[songIds.Count];
        try
        {
            var (final, archive) = (work.Create(isArchive ? ".zip" : ExtensionOf(format)), (ZipArchive?)null);
            var used = new HashSet<string>();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var running = new Queue<(Guid Id, Task<Converted> Task)>();
            try
            {
                for (var next = 0; next < songIds.Count || running.Count > 0;)
                {
                    while (next < songIds.Count && running.Count < MaxParallelJobs)
                    {
                        var index = next++;
                        var target = isArchive ? work.Create(ExtensionOf(format)) : final;
                        running.Enqueue((songIds[index], ConvertAsync(songIds[index], format, target, unknownArtist, value =>
                        {
                            done[index] = value;
                            progress?.Report(done.Sum() / done.Length);
                        }, stop.Token)));
                    }

                    var (id, task) = running.Dequeue();
                    var converted = await task.ConfigureAwait(false);
                    if (converted.Error is not null || converted.File is null)
                    {
                        failures.Add(new MusicExportFailure(converted.Title, converted.Artist, converted.Error));
                        continue;
                    }

                    succeeded++;
                    music += converted.Duration;
                    if (converted.Missing.Count > 0)
                    {
                        missing.Add(new MissingTags(converted.Title, converted.Artist, converted.Missing));
                    }

                    if (isArchive)
                    {
                        archive ??= new ZipArchive(new FileStream(final, FileMode.CreateNew, FileAccess.ReadWrite), ZipArchiveMode.Create);
                        var name = ExportNames.Unique(
                            used, $"{MusicFolder}/{ExportNames.Clean(converted.Artist)}", ExportNames.Clean(converted.Title), ExtensionOf(format));

                        // Ses zaten sıkıştırılmıştır; yeniden sıkıştırmak yalnız zaman alır.
                        await AddAsync(archive, name, converted.File, stop.Token).ConfigureAwait(false);
                        File.Delete(converted.File);
                    }
                }

                var report = new MusicExportReport
                {
                    At = startedAt,
                    Format = format,
                    Selected = songIds.Count,
                    Succeeded = succeeded,
                    Failures = failures,
                    MissingTags = missing,
                    Music = music,
                    Elapsed = clock.GetElapsedTime(stopwatch),
                };
                if (succeeded == 0)
                {
                    return new MusicExportResult(MusicExportError.NothingExported, report);
                }

                if (archive is not null)
                {
                    using var entry = archive.CreateEntry(ReportName).Open();

                    // Not Defteri Türkçe harfleri doğru göstersin diye BOM yazılır.
                    entry.Write([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(describe(report))]);
                }

                archive?.Dispose();
                archive = null;
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(final, path, overwrite: true);
                return new MusicExportResult(MusicExportError.None, report);
            }
            finally
            {
                // Hata olursa süren dönüştürmeler durur; dosyaları silinmeden önce bitmeleri beklenir.
                await stop.CancelAsync().ConfigureAwait(false);
                await Task.WhenAll(running.Select(item => item.Task.ContinueWith(_ => { }, TaskScheduler.Default))).ConfigureAwait(false);
                archive?.Dispose();
            }
        }
        catch (OperationCanceledException)
        {
            return new MusicExportResult(MusicExportError.Cancelled);
        }
        catch (MediaException exception) when (exception.Error == ImportError.NotEnoughSpace)
        {
            return new MusicExportResult(MusicExportError.NotEnoughSpace);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("music-export", exception);
            return new MusicExportResult(MusicExportError.StorageFailed);
        }
    }

    private static async Task AddAsync(ZipArchive archive, string name, string file, CancellationToken cancellationToken)
    {
        await using var target = archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
        await using var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, useAsync: true);
        await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Tek şarkının hatası diğerlerini durdurmaz; yalnız iptal ve dolu disk bütün işi bitirir.</summary>
    private async Task<Converted> ConvertAsync(
        Guid songId, MusicFormat format, string target, string unknownArtist, Action<double> report, CancellationToken cancellationToken)
    {
        // Bilgiler her şarkıda o andaki kütüphaneden alınır; iş sürerken yapılan düzeltme de dosyaya girer.
        var index = LibraryIndex.Of(library.Current);
        if (!index.Songs.TryGetValue(songId, out var song))
        {
            report(1);
            return new Converted("?", "", null, ImportError.SourceMissing, [], default);
        }

        var artist = index.PrimaryArtistOf(songId) is { } primary && primary.Id != Artist.Unknown.Id ? primary.Name : unknownArtist;
        if (workspace.Media is not { } media || !index.Media.TryGetValue(songId, out var asset) || !File.Exists(media.PathOf(asset.Id)))
        {
            report(1);
            return new Converted(song.Title, artist, null, null, [], default);
        }

        try
        {
            var missing = await exporter.ExportAsync(
                media.PathOf(asset.Id), target, format, TagsOf(index, song), new Callback(report), cancellationToken).ConfigureAwait(false);
            report(1);
            return new Converted(song.Title, artist, target, null, missing, TimeSpan.FromSeconds(song.Duration.TotalSeconds));
        }
        catch (MediaException exception) when (exception.Error != ImportError.NotEnoughSpace && !cancellationToken.IsCancellationRequested)
        {
            report(1);
            return new Converted(song.Title, artist, null, exception.Error, [], default);
        }
    }

    private SongTags TagsOf(LibraryIndex index, Song song)
    {
        var track = index.Tracks.GetValueOrDefault(song.Id);
        var artist = index.PrimaryArtistOf(song.Id);
        var lyrics = library.Current.Lyrics.Where(item => item.SongId == song.Id).OrderByDescending(item => item.IsActive).ThenBy(item => item.Order).FirstOrDefault();
        return new SongTags
        {
            Title = song.Title,

            // Sanatçısı bilinmeyen şarkıya uydurma ad yazılmaz; alan boş kalır.
            Artists = [.. (artist.Id == Artist.Unknown.Id ? [] : new[] { artist.Name }).Concat(index.GuestsOf(song.Id).Select(guest => guest.Name))],
            Album = index.AlbumOf(song.Id)?.Title ?? "",
            Genres = [.. index.GenresOfSong(song.Id).Select(genre => genre.Name)],
            ReleaseDate = song.ReleaseDate,
            DiscNumber = track?.DiscNumber,
            TrackNumber = track?.TrackNumber,
            Description = song.Description,
            Notes = song.Notes,
            Lyrics = lyrics is null ? null : LyricsService.Read(workspace.Lyrics, lyrics.TextId),
            Artwork = ReadArtwork(song.ArtworkId ?? index.AlbumOf(song.Id)?.ArtworkId),
            Additional = song.AdditionalMetadata,
        };
    }

    /// <summary>Kapağı okunamayan şarkı kapaksız aktarılır.</summary>
    private byte[]? ReadArtwork(Guid? id)
    {
        if (id is null)
        {
            return null;
        }

        try
        {
            using var source = workspace.Artwork.Open(id.Value);
            using var content = new MemoryStream();
            source.CopyTo(content);
            return content.ToArray();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private sealed record Converted(
        string Title, string Artist, string? File, ImportError? Error, IReadOnlyList<ExportField> Missing, TimeSpan Duration);

    private sealed class Callback(Action<double> action) : IProgress<double>
    {
        public void Report(double value) => action(value);
    }

    /// <summary>Hedefin yanındaki geçici dosyalar; iş nasıl biterse bitsin silinir.</summary>
    private sealed class WorkFiles(string path)
    {
        private readonly List<string> _files = [];

        public string Create(string extension)
        {
            var file = $"{path}.{Guid.NewGuid():N}.tmp{extension}";
            _files.Add(file);
            return file;
        }

        public void Delete()
        {
            foreach (var file in _files)
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Errors.Report("music-export", exception);
                    // Bir virüs tarayıcısı tutuyor olabilir; adı geçici olduğu için bitmiş dosya sanılmaz.
                }
            }
        }
    }
}
