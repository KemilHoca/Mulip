using System.Text.Json;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Demo'daki JSON deposunun şifreli karşılığı; aynı sözleşmeyi uygular. Her kayıt türü ayrı dosyadadır ve
/// yalnız içeriği değişen dosyalar yeniden şifrelenir.
/// </summary>
internal sealed class EncryptedLibraryRepository(AccountVault vault) : ILibraryRepository
{
    private Dictionary<string, byte[]> _lastContent = [];

    public static Dictionary<string, byte[]> Serialize(LibraryData data) => new()
    {
        [VaultDocuments.Songs] = VaultDocument<IReadOnlyList<Song>>.Serialize(data.Songs),
        [VaultDocuments.Artists] = VaultDocument<IReadOnlyList<Artist>>.Serialize(data.Artists),
        [VaultDocuments.SongArtists] = VaultDocument<IReadOnlyList<SongArtistRelation>>.Serialize(data.SongArtists),
        [VaultDocuments.Trash] = VaultDocument<IReadOnlyList<TrashedSong>>.Serialize(data.Trash),
        [VaultDocuments.Tombstones] = VaultDocument<IReadOnlyList<Tombstone>>.Serialize(data.Tombstones),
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

    private static async Task<(LibraryData? Data, Dictionary<string, byte[]> Content)> ReadAsync(
        Func<string, CancellationToken, Task<byte[]?>> read, CancellationToken cancellationToken)
    {
        var content = new Dictionary<string, byte[]>();
        foreach (var name in VaultDocuments.Library)
        {
            if (await read(name, cancellationToken).ConfigureAwait(false) is not { } document)
            {
                return (null, content);
            }

            content[name] = document;
        }

        var data = new LibraryData
        {
            Songs = Parse<Song>(VaultDocuments.Songs),
            Artists = Parse<Artist>(VaultDocuments.Artists),
            SongArtists = Parse<SongArtistRelation>(VaultDocuments.SongArtists),
            Trash = Parse<TrashedSong>(VaultDocuments.Trash),
            Tombstones = Parse<Tombstone>(VaultDocuments.Tombstones),
        };
        return (data.IsConsistent() ? data : null, content);

        IReadOnlyList<T> Parse<T>(string name)
            where T : class
        {
            var items = VaultDocument<IReadOnlyList<T>>.Parse(content[name]);
            return items.Contains(null!) ? throw new JsonException("Boş kayıt.") : items;
        }
    }
}
