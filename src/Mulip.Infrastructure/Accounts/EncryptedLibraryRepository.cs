using System.Text.Json;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Infrastructure.Library;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Demo'daki JSON deposunun şifreli karşılığı; aynı sözleşmeyi uygular. Her kayıt türü ayrı dosyadadır ve
/// yalnız içeriği değişen dosyalar yeniden şifrelenir.
/// </summary>
internal sealed class EncryptedLibraryRepository(AccountVault vault) : ILibraryRepository
{
    private const int CurrentVersion = 4;

    private Dictionary<string, byte[]> _lastContent = [];

    public static Dictionary<string, byte[]> Serialize(LibraryData data) => new()
    {
        [VaultDocuments.Songs] = VaultDocument<IReadOnlyList<Song>>.Serialize(data.Songs, CurrentVersion),
        [VaultDocuments.Artists] = VaultDocument<IReadOnlyList<Artist>>.Serialize(data.Artists, CurrentVersion),
        [VaultDocuments.SongArtists] = VaultDocument<IReadOnlyList<SongArtistRelation>>.Serialize(data.SongArtists, CurrentVersion),
        [VaultDocuments.Trash] = VaultDocument<IReadOnlyList<TrashedSong>>.Serialize(data.Trash, CurrentVersion),
        [VaultDocuments.Tombstones] = VaultDocument<IReadOnlyList<Tombstone>>.Serialize(data.Tombstones, CurrentVersion),
        [VaultDocuments.Media] = VaultDocument<IReadOnlyList<MediaAsset>>.Serialize(data.Media, CurrentVersion),
        [VaultDocuments.Albums] = VaultDocument<IReadOnlyList<Album>>.Serialize(data.Albums, CurrentVersion),
        [VaultDocuments.AlbumTracks] = VaultDocument<IReadOnlyList<AlbumTrack>>.Serialize(data.AlbumTracks, CurrentVersion),
        [VaultDocuments.Genres] = VaultDocument<IReadOnlyList<Genre>>.Serialize(data.Genres, CurrentVersion),
        [VaultDocuments.SongGenres] = VaultDocument<IReadOnlyList<SongGenre>>.Serialize(data.SongGenres, CurrentVersion),
        [VaultDocuments.ArtistGenres] = VaultDocument<IReadOnlyList<ArtistGenre>>.Serialize(data.ArtistGenres, CurrentVersion),
        [VaultDocuments.ArtistImages] = VaultDocument<IReadOnlyList<ArtistImage>>.Serialize(data.ArtistImages, CurrentVersion),
        [VaultDocuments.Playlists] = VaultDocument<IReadOnlyList<Playlist>>.Serialize(data.Playlists, CurrentVersion),
        [VaultDocuments.PlaylistTracks] = VaultDocument<IReadOnlyList<PlaylistTrack>>.Serialize(data.PlaylistTracks, CurrentVersion),
        [VaultDocuments.Favorites] = VaultDocument<IReadOnlyList<Favorite>>.Serialize(data.Favorites, CurrentVersion),
        [VaultDocuments.Orders] = VaultDocument<IReadOnlyList<CustomOrder>>.Serialize(data.Orders, CurrentVersion),
        [VaultDocuments.TrashedArtists] = VaultDocument<IReadOnlyList<TrashedArtist>>.Serialize(data.TrashedArtists, CurrentVersion),
        [VaultDocuments.TrashedAlbums] = VaultDocument<IReadOnlyList<TrashedAlbum>>.Serialize(data.TrashedAlbums, CurrentVersion),
        [VaultDocuments.TrashedPlaylists] = VaultDocument<IReadOnlyList<TrashedPlaylist>>.Serialize(data.TrashedPlaylists, CurrentVersion),
        [VaultDocuments.TrashedImages] = VaultDocument<IReadOnlyList<TrashedImage>>.Serialize(data.TrashedImages, CurrentVersion),
        [VaultDocuments.Lyrics] = VaultDocument<IReadOnlyList<LyricsVersion>>.Serialize(data.Lyrics, CurrentVersion),
        [VaultDocuments.Videos] = VaultDocument<IReadOnlyList<Video>>.Serialize(data.Videos, CurrentVersion),
        [VaultDocuments.SongVideos] = VaultDocument<IReadOnlyList<SongVideo>>.Serialize(data.SongVideos, CurrentVersion),
        [VaultDocuments.Canvases] = VaultDocument<IReadOnlyList<SongCanvas>>.Serialize(data.Canvases, CurrentVersion),
        [VaultDocuments.TrashedVideos] = VaultDocument<IReadOnlyList<TrashedVideo>>.Serialize(data.TrashedVideos, CurrentVersion),
        [VaultDocuments.TrashedCanvases] = VaultDocument<IReadOnlyList<TrashedCanvas>>.Serialize(data.TrashedCanvases, CurrentVersion),
        [VaultDocuments.TrashedLyrics] = VaultDocument<IReadOnlyList<TrashedLyrics>>.Serialize(data.TrashedLyrics, CurrentVersion),
    };

    public async Task<LibraryLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        _lastContent = [];
        try
        {
            var (data, content) = await ReadAsync(vault.ReadAsync, cancellationToken).ConfigureAwait(false);
            if (data is null)
            {
                return new(LibraryLoadStatus.Corrupt, LibraryData.Empty);
            }

            _lastContent = content;
            return new(LibraryLoadStatus.Loaded, data);
        }
        catch (Exception exception) when (exception is VaultDamagedException or JsonException)
        {
            return new(LibraryLoadStatus.Corrupt, LibraryData.Empty);
        }
        catch (NewerFormatException)
        {
            return new(LibraryLoadStatus.NewerVersion, LibraryData.Empty);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new(LibraryLoadStatus.Unavailable, LibraryData.Empty);
        }
    }

    public async Task SaveAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        var content = Serialize(data);
        var changed = content
            .Where(document => !_lastContent.TryGetValue(document.Key, out var last) || !last.AsSpan().SequenceEqual(document.Value))
            .ToDictionary();
        if (changed.Count > 0)
        {
            // Eski sürüm hesap açılırken değiştirilmez; ilk kayıttan önce şifreli dosyalarının kopyası ayrılır.
            if (_lastContent.TryGetValue(VaultDocuments.Songs, out var songs)
                && VaultDocument.VersionOf(songs) is { } version and < CurrentVersion)
            {
                await vault.PreserveLibraryVersionAsync($"version{version}").ConfigureAwait(false);
            }

            await vault.CommitAsync(changed, cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        _lastContent = content;
    }

    public async Task<LibraryData?> LoadPreviousAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return (await ReadAsync(vault.ReadPreviousAsync, cancellationToken).ConfigureAwait(false)).Data;
        }
        catch (Exception exception) when (exception
            is VaultDamagedException or JsonException or NewerFormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public async Task ReplaceCorruptAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        await vault.PreserveDamagedAsync().ConfigureAwait(false);
        var content = Serialize(data);
        await vault.CommitAsync(content, keepPrevious: true, cancellationToken).ConfigureAwait(false);
        _lastContent = content;
    }

    internal static async Task<(LibraryData? Data, Dictionary<string, byte[]> Content)> ReadAsync(
        Func<string, CancellationToken, Task<byte[]?>> read, CancellationToken cancellationToken)
    {
        var content = new Dictionary<string, byte[]>();
        foreach (var name in VaultDocuments.Library)
        {
            if (await read(name, cancellationToken).ConfigureAwait(false) is { } document)
            {
                content[name] = document;
            }
            else if (!content.TryGetValue(VaultDocuments.Songs, out var songs)
                || VaultDocument.VersionOf(songs) >= VaultDocuments.IntroducedIn(name))
            {
                return (null, content);
            }
        }

        var data = new LibraryData
        {
            Songs = Parse<Song>(VaultDocuments.Songs),
            Artists = Parse<Artist>(VaultDocuments.Artists),
            SongArtists = Parse<SongArtistRelation>(VaultDocuments.SongArtists),
            Trash = Parse<TrashedSong>(VaultDocuments.Trash),
            Tombstones = Parse<Tombstone>(VaultDocuments.Tombstones),
            Media = Parse<MediaAsset>(VaultDocuments.Media),
            Albums = Parse<Album>(VaultDocuments.Albums),
            AlbumTracks = Parse<AlbumTrack>(VaultDocuments.AlbumTracks),
            Genres = Parse<Genre>(VaultDocuments.Genres),
            SongGenres = Parse<SongGenre>(VaultDocuments.SongGenres),
            ArtistGenres = Parse<ArtistGenre>(VaultDocuments.ArtistGenres),
            ArtistImages = Parse<ArtistImage>(VaultDocuments.ArtistImages),
            Playlists = Parse<Playlist>(VaultDocuments.Playlists),
            PlaylistTracks = Parse<PlaylistTrack>(VaultDocuments.PlaylistTracks),
            Favorites = Parse<Favorite>(VaultDocuments.Favorites),
            Orders = Parse<CustomOrder>(VaultDocuments.Orders),
            TrashedArtists = Parse<TrashedArtist>(VaultDocuments.TrashedArtists),
            TrashedAlbums = Parse<TrashedAlbum>(VaultDocuments.TrashedAlbums),
            TrashedPlaylists = Parse<TrashedPlaylist>(VaultDocuments.TrashedPlaylists),
            TrashedImages = Parse<TrashedImage>(VaultDocuments.TrashedImages),
            Lyrics = Parse<LyricsVersion>(VaultDocuments.Lyrics),
            Videos = Parse<Video>(VaultDocuments.Videos),
            SongVideos = Parse<SongVideo>(VaultDocuments.SongVideos),
            Canvases = Parse<SongCanvas>(VaultDocuments.Canvases),
            TrashedVideos = Parse<TrashedVideo>(VaultDocuments.TrashedVideos),
            TrashedCanvases = Parse<TrashedCanvas>(VaultDocuments.TrashedCanvases),
            TrashedLyrics = Parse<TrashedLyrics>(VaultDocuments.TrashedLyrics),
        };
        return (!LibraryNulls.Contains(data) && data.IsConsistent() ? data : null, content);

        IReadOnlyList<T> Parse<T>(string name)
            where T : class =>
            content.TryGetValue(name, out var document)
                ? VaultDocument<IReadOnlyList<T>>.Parse(document, CurrentVersion)
                : [];
    }
}
