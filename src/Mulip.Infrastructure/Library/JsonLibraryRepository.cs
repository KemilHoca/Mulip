using System.Text.Json;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Library;

/// <summary>Kütüphaneyi tek JSON dosyasında tutar; böylece birden çok kaydı değiştiren işlem bölünmeden yazılır.</summary>
public sealed class JsonLibraryRepository(MulipDataPaths paths) : ILibraryRepository
{
    /// <summary>2: müzik dosyası, albüm, tür ve ek şarkı bilgileri (Aşama 6).</summary>
    private const int CurrentSchemaVersion = 2;

    /// <summary>Son okunan veya yazılan sağlam içerik; dışarıdan değişikliği fark etmek ve önceki sürümü saklamak için.</summary>
    private byte[]? _lastKnownContent;

    public async Task<LibraryLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        _lastKnownContent = null;
        try
        {
            var content = await ReadIfExistsAsync(paths.DemoLibraryFile, cancellationToken).ConfigureAwait(false);
            if (content is null)
            {
                return new(LibraryLoadStatus.NotFound, LibraryData.Empty);
            }

            var result = Parse(content);
            if (result.Status == LibraryLoadStatus.Loaded)
            {
                _lastKnownContent = content;
            }

            return result;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new(LibraryLoadStatus.Unavailable, LibraryData.Empty);
        }
    }

    public async Task SaveAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        // Dosya dışarıdan silindiyse yeniden oluşturulur; dışarıdan değiştirildiyse üzerine yazılmaz.
        var onDisk = await ReadIfExistsAsync(paths.DemoLibraryFile, cancellationToken).ConfigureAwait(false);
        if (onDisk is not null && (_lastKnownContent is null || !onDisk.AsSpan().SequenceEqual(_lastKnownContent)))
        {
            throw new LibraryChangedOutsideException();
        }

        if (_lastKnownContent is not null)
        {
            await AtomicFileWriter.WriteAsync(paths.DemoPreviousLibraryFile, _lastKnownContent, cancellationToken)
                .ConfigureAwait(false);

            // Sürüm 1 dosyası açılırken değiştirilmez; ilk kayıttan önce kalıcı bir kopyası ayrılır.
            if (VersionOf(_lastKnownContent) == 1 && !File.Exists(paths.DemoVersion1LibraryFile))
            {
                await AtomicFileWriter.WriteAsync(paths.DemoVersion1LibraryFile, _lastKnownContent, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        await WriteAsync(data, cancellationToken).ConfigureAwait(false);
    }

    public async Task<LibraryData?> LoadPreviousAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await ReadIfExistsAsync(paths.DemoPreviousLibraryFile, cancellationToken).ConfigureAwait(false);
            return content is not null && Parse(content) is { Status: LibraryLoadStatus.Loaded } result ? result.Data : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public async Task ReplaceCorruptAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        // Kopya alınamazsa hata oluşur ve bozuk dosyaya dokunulmaz.
        if (File.Exists(paths.DemoLibraryFile))
        {
            var copyName = $"library.corrupt-{DateTime.UtcNow:yyyyMMdd'T'HHmmssfff'Z'}.json";
            File.Copy(paths.DemoLibraryFile, Path.Combine(paths.DemoDirectory, copyName));
        }

        await WriteAsync(data, cancellationToken).ConfigureAwait(false);
    }

    private static LibraryLoadResult Parse(byte[] content)
    {
        try
        {
            // Sürüm önce tek başına okunur: yeni sürümün bilinmeyen alanları dosyayı "bozuk" göstermemelidir.
            var version = VersionOf(content);
            if (version > CurrentSchemaVersion)
            {
                return new(LibraryLoadStatus.NewerVersion, LibraryData.Empty);
            }

            // Sürüm 1'de yeni listeler yoktur; boş kabul edilir, var olan kayıtlar aynen okunur.
            if (version is >= 1 and <= CurrentSchemaVersion
                && JsonSerializer.Deserialize<LibraryDocument>(content, MulipJson.Options)?.ToData() is { } data
                && data.IsConsistent())
            {
                return new(LibraryLoadStatus.Loaded, data);
            }
        }
        catch (JsonException)
        {
            // Aşağıda bozuk olarak bildirilir.
        }

        return new(LibraryLoadStatus.Corrupt, LibraryData.Empty);
    }

    private static int? VersionOf(byte[] content) =>
        JsonSerializer.Deserialize<VersionHeader>(content, MulipJson.Options)?.SchemaVersion;

    private static async Task<byte[]?> ReadIfExistsAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private async Task WriteAsync(LibraryData data, CancellationToken cancellationToken)
    {
        var content = JsonSerializer.SerializeToUtf8Bytes(LibraryDocument.From(data), MulipJson.Options);
        await AtomicFileWriter.WriteAsync(paths.DemoLibraryFile, content, cancellationToken).ConfigureAwait(false);
        _lastKnownContent = content;
    }

    private sealed record VersionHeader(int SchemaVersion);

    private sealed record LibraryDocument
    {
        public required int SchemaVersion { get; init; }

        public required IReadOnlyList<Song> Songs { get; init; }

        public required IReadOnlyList<Artist> Artists { get; init; }

        public required IReadOnlyList<SongArtistRelation> SongArtists { get; init; }

        public required IReadOnlyList<TrashedSong> Trash { get; init; }

        public required IReadOnlyList<Tombstone> Tombstones { get; init; }

        public IReadOnlyList<MediaAsset>? Media { get; init; }

        public IReadOnlyList<Album>? Albums { get; init; }

        public IReadOnlyList<AlbumTrack>? AlbumTracks { get; init; }

        public IReadOnlyList<Genre>? Genres { get; init; }

        public IReadOnlyList<SongGenre>? SongGenres { get; init; }

        public static LibraryDocument From(LibraryData data) => new()
        {
            SchemaVersion = CurrentSchemaVersion,
            Songs = data.Songs,
            Artists = data.Artists,
            SongArtists = data.SongArtists,
            Trash = data.Trash,
            Tombstones = data.Tombstones,
            Media = data.Media,
            Albums = data.Albums,
            AlbumTracks = data.AlbumTracks,
            Genres = data.Genres,
            SongGenres = data.SongGenres,
        };

        /// <returns>Kütüphane; sürüm 2'de bir bölüm eksikse veya listelerde boş kayıt varsa <c>null</c>.</returns>
        public LibraryData? ToData()
        {
            if (SchemaVersion > 1 && (Media is null || Albums is null || AlbumTracks is null || Genres is null || SongGenres is null))
            {
                return null;
            }

            var data = new LibraryData
            {
                Songs = Songs,
                Artists = Artists,
                SongArtists = SongArtists,
                Trash = Trash,
                Tombstones = Tombstones,
                Media = Media ?? [],
                Albums = Albums ?? [],
                AlbumTracks = AlbumTracks ?? [],
                Genres = Genres ?? [],
                SongGenres = SongGenres ?? [],
            };
            return LibraryNulls.Contains(data) ? null : data;
        }
    }
}
