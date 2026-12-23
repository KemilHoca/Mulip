using System.Text.Json;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Library;

/// <summary>Kütüphaneyi tek JSON dosyasında tutar; böylece birden çok kaydı değiştiren işlem bölünmeden yazılır.</summary>
public sealed class JsonLibraryRepository(PlainFolderLayout folder) : ILibraryRepository
{
    public JsonLibraryRepository(MulipDataPaths paths)
        : this(paths.Demo)
    {
    }

    /// <summary>2: müzik dosyası, albüm, tür (Aşama 6). 3: çalma listesi, favori, sanatçı profili, özel sıra (Aşama 8).
    /// 4: söz, video, Canvas (Aşama 9).</summary>
    /// <summary>
    /// Sürüm 5'te yeni bölüm yoktur; müzik kopyası MP3 ve AAC de olabilir. Numara, bunu bilmeyen eski Mulip dosyayı açıp müzikleri
    /// kayıp sanmasın diye artırıldı.
    /// </summary>
    private const int CurrentSchemaVersion = 5;

    /// <summary>Son okunan veya yazılan sağlam içerik; dışarıdan değişikliği fark etmek ve önceki sürümü saklamak için.</summary>
    private byte[]? _lastKnownContent;

    /// <summary>Kütüphanenin library.json dosyasını okur. Okunan içerik hatırlanır; kaydederken dosyanın dışarıdan değişip değişmediği buna bakılarak anlaşılır.</summary>
    public async Task<LibraryLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        _lastKnownContent = null;
        try
        {
            var content = await ReadIfExistsAsync(folder.LibraryFile, cancellationToken).ConfigureAwait(false);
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

    /// <summary>
    /// Kütüphaneyi kaydeder. Dosya bu arada başka bir program tarafından değiştirildiyse üzerine yazmaz, hata verir.
    /// Kaydetmeden önce mevcut dosya önceki sürüm olarak saklanır.
    /// </summary>
    public async Task SaveAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        // Dosya dışarıdan silindiyse yeniden oluşturulur; dışarıdan değiştirildiyse üzerine yazılmaz.
        var onDisk = await ReadIfExistsAsync(folder.LibraryFile, cancellationToken).ConfigureAwait(false);
        if (onDisk is not null && (_lastKnownContent is null || !onDisk.AsSpan().SequenceEqual(_lastKnownContent)))
        {
            throw new LibraryChangedOutsideException();
        }

        if (_lastKnownContent is not null)
        {
            await AtomicFileWriter.WriteAsync(folder.PreviousLibraryFile, _lastKnownContent, cancellationToken)
                .ConfigureAwait(false);

            // Eski sürüm dosya açılırken değiştirilmez; ilk kayıttan önce kalıcı bir kopyası ayrılır.
            if (VersionOf(_lastKnownContent) is { } version and < CurrentSchemaVersion && folder.OldLibraryFile(version) is var copy && !File.Exists(copy))
            {
                await AtomicFileWriter.WriteAsync(copy, _lastKnownContent, cancellationToken).ConfigureAwait(false);
            }
        }

        await WriteAsync(data, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Kurtarma için saklanan önceki geçerli sürümü okur; yoksa veya o da bozuksa null döner.</summary>
    public async Task<LibraryData?> LoadPreviousAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await ReadIfExistsAsync(folder.PreviousLibraryFile, cancellationToken).ConfigureAwait(false);
            return content is not null && Parse(content) is { Status: LibraryLoadStatus.Loaded } result ? result.Data : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Bozuk dosyanın tarihli kopyasını alır, sonra yeni veriyi yazar. Kopya alınamazsa bozuk dosyaya dokunulmaz.</summary>
    public async Task ReplaceCorruptAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        // Kopya alınamazsa hata oluşur ve bozuk dosyaya dokunulmaz.
        if (File.Exists(folder.LibraryFile))
        {
            var copyName = $"library.corrupt-{DateTime.UtcNow:yyyyMMdd'T'HHmmssfff'Z'}.json";
            File.Copy(folder.LibraryFile, Path.Combine(folder.Directory, copyName));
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

            // Eski sürümde yeni listeler yoktur; boş kabul edilir, var olan kayıtlar aynen okunur.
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
        await AtomicFileWriter.WriteAsync(folder.LibraryFile, content, cancellationToken).ConfigureAwait(false);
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

        public IReadOnlyList<ArtistGenre>? ArtistGenres { get; init; }

        public IReadOnlyList<ArtistImage>? ArtistImages { get; init; }

        public IReadOnlyList<Playlist>? Playlists { get; init; }

        public IReadOnlyList<PlaylistTrack>? PlaylistTracks { get; init; }

        public IReadOnlyList<Favorite>? Favorites { get; init; }

        public IReadOnlyList<CustomOrder>? Orders { get; init; }

        public IReadOnlyList<TrashedArtist>? TrashedArtists { get; init; }

        public IReadOnlyList<TrashedAlbum>? TrashedAlbums { get; init; }

        public IReadOnlyList<TrashedPlaylist>? TrashedPlaylists { get; init; }

        public IReadOnlyList<TrashedImage>? TrashedImages { get; init; }

        public IReadOnlyList<LyricsVersion>? Lyrics { get; init; }

        public IReadOnlyList<Video>? Videos { get; init; }

        public IReadOnlyList<SongVideo>? SongVideos { get; init; }

        public IReadOnlyList<SongCanvas>? Canvases { get; init; }

        public IReadOnlyList<TrashedVideo>? TrashedVideos { get; init; }

        public IReadOnlyList<TrashedCanvas>? TrashedCanvases { get; init; }

        public IReadOnlyList<TrashedLyrics>? TrashedLyrics { get; init; }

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
            ArtistGenres = data.ArtistGenres,
            ArtistImages = data.ArtistImages,
            Playlists = data.Playlists,
            PlaylistTracks = data.PlaylistTracks,
            Favorites = data.Favorites,
            Orders = data.Orders,
            TrashedArtists = data.TrashedArtists,
            TrashedAlbums = data.TrashedAlbums,
            TrashedPlaylists = data.TrashedPlaylists,
            TrashedImages = data.TrashedImages,
            Lyrics = data.Lyrics,
            Videos = data.Videos,
            SongVideos = data.SongVideos,
            Canvases = data.Canvases,
            TrashedVideos = data.TrashedVideos,
            TrashedCanvases = data.TrashedCanvases,
            TrashedLyrics = data.TrashedLyrics,
        };

        /// <returns>Kütüphane; sürümünde bulunması gereken bir bölüm eksikse veya listelerde boş kayıt varsa <c>null</c>.</returns>
        public LibraryData? ToData()
        {
            if (SchemaVersion > 1 && (Media is null || Albums is null || AlbumTracks is null || Genres is null || SongGenres is null))
            {
                return null;
            }

            if (SchemaVersion > 2 && (ArtistGenres is null || ArtistImages is null || Playlists is null || PlaylistTracks is null
                || Favorites is null || Orders is null || TrashedArtists is null || TrashedAlbums is null
                || TrashedPlaylists is null || TrashedImages is null))
            {
                return null;
            }

            if (SchemaVersion > 3 && (Lyrics is null || Videos is null || SongVideos is null || Canvases is null
                || TrashedVideos is null || TrashedCanvases is null || TrashedLyrics is null))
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
                ArtistGenres = ArtistGenres ?? [],
                ArtistImages = ArtistImages ?? [],
                Playlists = Playlists ?? [],
                PlaylistTracks = PlaylistTracks ?? [],
                Favorites = Favorites ?? [],
                Orders = Orders ?? [],
                TrashedArtists = TrashedArtists ?? [],
                TrashedAlbums = TrashedAlbums ?? [],
                TrashedPlaylists = TrashedPlaylists ?? [],
                TrashedImages = TrashedImages ?? [],
                Lyrics = Lyrics ?? [],
                Videos = Videos ?? [],
                SongVideos = SongVideos ?? [],
                Canvases = Canvases ?? [],
                TrashedVideos = TrashedVideos ?? [],
                TrashedCanvases = TrashedCanvases ?? [],
                TrashedLyrics = TrashedLyrics ?? [],
            };
            return LibraryNulls.Contains(data) ? null : data;
        }
    }
}
