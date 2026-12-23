using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Library;
using Mulip.Infrastructure.Preferences;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.PlainAccounts;

/// <summary>Şifresiz klasördeki belgeleri birleştirilecek kayıtlara çevirir ve geri yazar; hesap ve yedek aynı yoldan okunur.</summary>
internal static class PlainContent
{
    /// <returns>Kütüphane veya hesap belgesi okunamıyorsa <c>null</c>. Henüz şarkı eklenmemiş hesabın kütüphanesi boştur.</returns>
    public static async Task<AccountContent?> ReadAsync(string folder, CancellationToken cancellationToken)
    {
        var layout = new PlainFolderLayout(folder);
        var library = await new JsonLibraryRepository(layout).LoadAsync(cancellationToken).ConfigureAwait(false);
        var (_, account) = await PlainAccountDocument.ReadAsync(folder).ConfigureAwait(false);
        if (library.Status is not (LibraryLoadStatus.Loaded or LibraryLoadStatus.NotFound) || account is null)
        {
            return null;
        }

        var data = library.Status == LibraryLoadStatus.Loaded ? library.Data : LibraryData.Empty;

        var documents = new JsonDocumentStore(folder);
        var history = new Dictionary<string, HistoryMonth>();
        foreach (var name in documents.List(DocumentNames.HistoryPrefix))
        {
            if (await OptionalAsync<HistoryMonth>(name).ConfigureAwait(false) is { } month && ListeningHistory.IsValid(month))
            {
                history[name] = month;
            }
        }

        var preferences = await new JsonPreferencesStore(layout.SettingsFile).LoadAsync(cancellationToken).ConfigureAwait(false);
        return new AccountContent
        {
            Library = data,
            Profile = account.Profile,
            Preferences = preferences.Status == PreferencesLoadStatus.Loaded ? preferences.Preferences : AppPreferences.Default,
            History = history,
            Goals = await OptionalAsync<GoalBook>(DocumentNames.Goals).ConfigureAwait(false) is { } goals && goals.IsValid() ? goals : GoalBook.Empty,
            Mix = await OptionalAsync<MixSettings>(DocumentNames.Mix).ConfigureAwait(false) is { } mix && mix.IsValid() ? mix : MixSettings.Default,
            Operations = await OptionalAsync<OperationBook>(DocumentNames.Operations).ConfigureAwait(false) ?? new OperationBook([]),
        };

        // Bu belgeler bozuksa kütüphane yine birleştirilir.
        async Task<T?> OptionalAsync<T>(string name)
            where T : class
        {
            try
            {
                return await documents.ReadAsync<T>(name, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException)
            {
                return null;
            }
        }
    }

    /// <summary>Kayıtları boş bir hazırlık klasörüne yazar; <c>account.json</c> verilen kilitle yazılır.</summary>
    public static async Task WriteAsync(string folder, Guid accountId, AccountContent content, PlainLockDocument? lockDocument, CancellationToken cancellationToken)
    {
        var layout = new PlainFolderLayout(folder);
        await new JsonLibraryRepository(layout).SaveAsync(content.Library, cancellationToken).ConfigureAwait(false);
        await new JsonPreferencesStore(layout.SettingsFile).SaveAsync(content.Preferences, cancellationToken).ConfigureAwait(false);
        var documents = new JsonDocumentStore(folder);
        await documents.SaveAsync(DocumentNames.Goals, content.Goals, cancellationToken).ConfigureAwait(false);
        await documents.SaveAsync(DocumentNames.Mix, content.Mix, cancellationToken).ConfigureAwait(false);
        await documents.SaveAsync(DocumentNames.Operations, content.Operations, cancellationToken).ConfigureAwait(false);
        foreach (var (name, month) in content.History)
        {
            await documents.SaveAsync(name, month, cancellationToken).ConfigureAwait(false);
        }

        await PlainAccountDocument.Create(accountId, content.Profile, lockDocument).WriteAsync(folder).ConfigureAwait(false);
    }

    /// <summary>Kayıtların kullandığı medya dosyaları, hesap klasörüne göreli adlarıyla (<c>/</c> ile).</summary>
    public static HashSet<string> MediaOf(LibraryData library, Guid? photoId)
    {
        var paths = library.AllMedia().Select(media => $"Music/{media.Id:D}{ArchiveFormat.ExtensionOf(media.Archive)}").ToHashSet(StringComparer.Ordinal);
        foreach (var file in library.AllFiles())
        {
            paths.Add(PathOf(file));
        }

        if (photoId is { } photo)
        {
            paths.Add(PathOf(new ManagedFile(ManagedFileKind.Artwork, photo)));
        }

        return paths;
    }

    public static string PathOf(ManagedFile file) => file.Kind switch
    {
        ManagedFileKind.Artwork => $"Artwork/{file.Id:D}.jpg",
        ManagedFileKind.Lyrics => $"Lyrics/{file.Id:D}.json",
        ManagedFileKind.Video => $"Videos/{file.Id:D}.mp4",
        _ => $"Canvas/{file.Id:D}.mp4",
    };
}
