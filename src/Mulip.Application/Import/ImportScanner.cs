using System.Globalization;
using Mulip.Core.Library;

namespace Mulip.Application.Import;

/// <summary>Ön izlemeye girecek dosya: oturum kaydı, okunan bilgiler ve yaklaşık arşiv boyutu.</summary>
public sealed record ImportCandidate(ImportItem Item, SourceMetadata Metadata, long EstimatedBytes);

public sealed record ImportScanResult
{
    public IReadOnlyList<ImportCandidate> Candidates { get; init; } = [];

    /// <summary>Tek tek seçilen ama desteklenmeyen dosyalar. Klasörden gelenler sessizce atlanır.</summary>
    public IReadOnlyList<string> Unsupported { get; init; } = [];

    /// <summary>Bu oturumda zaten seçilmiş dosyalar.</summary>
    public IReadOnlyList<string> AlreadySelected { get; init; } = [];

    public IReadOnlyList<string> Unreadable { get; init; } = [];

    /// <summary>İçinde ses olmayan videolar.</summary>
    public IReadOnlyList<string> SilentVideos { get; init; } = [];

    /// <summary>Klasörden gelen videoların sayısı. Klip klasörleri şarkı listesine karışmasın diye yalnız tek tek seçilen videonun sesi alınır.</summary>
    public int SkippedVideos { get; init; }
}

/// <summary>Dosya ve klasörleri tarar, bilgilerini okur. Hiçbir şey yazmaz.</summary>
public sealed class ImportScanner(IMediaReader reader)
{
    private const int ParallelReads = 4;

    private static readonly HashSet<string> Extensions =
        new(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".flac", ".m4a", ".ogg", ".wma" };

    /// <summary>Yalnız sesi alınan video biçimleri.</summary>
    private static readonly HashSet<string> VideoFiles =
        new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mov", ".mkv", ".avi", ".webm", ".wmv", ".mpeg", ".mpg", ".flv", ".3gp" };

    public static IReadOnlyCollection<string> SupportedExtensions => Extensions;

    public static IReadOnlyCollection<string> VideoExtensions => VideoFiles;

    public static bool IsVideo(string path) => VideoFiles.Contains(Path.GetExtension(path));

    /// <param name="alreadySelected">Ön izlemede bulunan dosyaların tam yolları.</param>
    /// <param name="progress">Okunan ve toplam dosya sayısı.</param>
    public async Task<ImportScanResult> ScanAsync(
        IReadOnlyList<string> paths,
        IReadOnlyCollection<string> alreadySelected,
        IProgress<(int Done, int Total)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var unsupported = new List<string>();
        var duplicates = new List<string>();
        var files = new List<string>();
        var skippedVideos = 0;
        var seen = new HashSet<string>(alreadySelected, PathComparer);

        foreach (var path in paths.Select(Path.GetFullPath))
        {
            var isFolder = Directory.Exists(path);
            var found = isFolder
                ? await Task.Run(() => FilesIn(path).ToList(), cancellationToken)
                : [path];
            foreach (var file in found)
            {
                var isVideo = IsVideo(file);
                if (isFolder && isVideo)
                {
                    skippedVideos++;
                }
                else if (!isVideo && !Extensions.Contains(Path.GetExtension(file)))
                {
                    if (!isFolder)
                    {
                        unsupported.Add(file);
                    }
                }
                else if (seen.Add(file))
                {
                    files.Add(file);
                }
                else
                {
                    duplicates.Add(file);
                }
            }
        }

        var results = new ImportCandidate?[files.Count];
        var isSilent = new bool[files.Count];
        var done = 0;
        progress?.Report((0, files.Count));
        await Parallel.ForEachAsync(
            Enumerable.Range(0, files.Count),
            new ParallelOptions { MaxDegreeOfParallelism = ParallelReads, CancellationToken = cancellationToken },
            async (index, token) =>
            {
                (results[index], isSilent[index]) = await TryReadAsync(files[index], token);
                progress?.Report((Interlocked.Increment(ref done), files.Count));
            });

        return new ImportScanResult
        {
            Candidates = [.. results.OfType<ImportCandidate>()],
            Unsupported = unsupported,
            AlreadySelected = duplicates,
            Unreadable = [.. files.Where((_, index) => results[index] is null && !isSilent[index])],
            SilentVideos = [.. files.Where((_, index) => isSilent[index])],
            SkippedVideos = skippedVideos,
        };
    }

    private static StringComparer PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>Klasör düzenini korur: önce klasörün kendi dosyaları, sonra alt klasörler; ikisi de alfabetik.</summary>
    private static IEnumerable<string> FilesIn(string folder)
    {
        // Kısayol klasörler (junction) sonsuz döngü oluşturabileceği için izlenmez.
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var order = StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);

        foreach (var file in Directory.EnumerateFiles(folder, "*", options).Order(order))
        {
            yield return file;
        }

        foreach (var file in Directory.EnumerateDirectories(folder, "*", options).Order(order).SelectMany(FilesIn))
        {
            yield return file;
        }
    }

    private async Task<(ImportCandidate? Candidate, bool IsSilentVideo)> TryReadAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var file = new FileInfo(path);
            var metadata = await reader.ReadAsync(path, cancellationToken);
            var candidate = new ImportCandidate(
                new ImportItem
                {
                    SongId = Guid.NewGuid(),
                    MediaId = Guid.NewGuid(),
                    ArtworkId = Guid.NewGuid(),
                    SourcePath = path,
                    SourceSize = file.Length,
                    SourceModifiedUtc = file.LastWriteTimeUtc,
                    AdditionalMetadata = metadata.AdditionalMetadata,
                    Fields = new ImportFields
                    {
                        Title = metadata.Title,
                        PrimaryArtist = metadata.Artists.FirstOrDefault() ?? "",
                        GuestArtists = [.. metadata.Artists.Skip(1)],
                        Album = metadata.Album,
                        AlbumKey = metadata.AlbumArtist.Length > 0 ? metadata.AlbumArtist : file.DirectoryName ?? "",
                        DiscNumber = metadata.DiscNumber,
                        TrackNumber = metadata.TrackNumber,
                        Genres = metadata.Genres,
                        ReleaseDate = metadata.ReleaseDate?.ToString() ?? "",
                        Description = metadata.Description,
                    },
                },
                metadata,
                EstimateArchive(metadata));
            return (candidate, false);
        }
        catch (MediaException exception) when (exception.Error == ImportError.UnsupportedContent && IsVideo(path))
        {
            return (null, true);
        }
        catch (Exception exception) when (exception is MediaException or IOException or UnauthorizedAccessException)
        {
            return (null, false);
        }
    }

    /// <summary>MP3 ve AAC olduğu gibi kalır; FLAC'ın boyutu içeriğe bağlıdır. Bu yalnız yer ayırmak ve kullanıcıyı uyarmak için bir tahmindir.</summary>
    private static long EstimateArchive(SourceMetadata metadata)
    {
        const double CompressionRatio = 0.7;
        AudioInfo audio = metadata.Audio;
        if (ArchiveFormat.ExtensionOf(audio) != ArchiveFormat.Flac && audio.BitRateKbps is { } rate)
        {
            return (long)(metadata.Duration.TotalSeconds * rate * 1000 / 8);
        }

        var bytesPerSample = audio.BitDepth > 16 ? 3 : 2;
        return (long)(metadata.Duration.TotalSeconds * audio.SampleRate * audio.Channels * bytesPerSample * CompressionRatio);
    }
}
