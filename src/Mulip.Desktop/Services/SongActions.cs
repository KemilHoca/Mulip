using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>
/// Şarkı listelerinin ortak işlemleri: onay ister, uygular ve sonucu bildirir. Kütüphane, sanatçı, albüm, liste ve
/// favoriler aynı işlemleri buradan kullanır.
/// </summary>
public sealed class SongActions(
    LibraryService library,
    PlaybackService playback,
    ArtworkService artwork,
    DialogService dialogs,
    NotificationService notifications,
    NavigationService navigation,
    IFilePicker files,
    LocalizationService localization,
    LibraryRunner runner,
    LyricsActions lyrics,
    VideoActions videos,
    VideoPlayerViewModel video,
    MusicExportActions exports,
    PreferencesService preferences)
{
    public LyricsActions Lyrics => lyrics;

    public VideoActions Videos => videos;

    public MusicExportActions Exports => exports;

    public VideoPlayerViewModel Video => video;

    public LibraryService Library => library;

    public PlaybackService Playback => playback;

    /// <summary>Şarkı listesi sütunlarının kaydedilmiş genişlikleri; bütün listeler aynısını kullanır.</summary>
    public IReadOnlyList<double> ColumnWidths => preferences.Current.SongColumnWidths;

    public void SaveColumnWidths(IReadOnlyList<double> widths) =>
        _ = preferences.UpdateAsync(current => current with { SongColumnWidths = widths });

    /// <summary>Kuyruğu verilen sırayla kurar ve seçilen şarkıdan başlar.</summary>
    /// <param name="source">Listenin geldiği yer; sağ panelde "nereden çalınıyor" olarak gösterilir.</param>
    public void Play(IReadOnlyList<Guid> order, Guid start, QueueSource? source = null)
    {
        playback.PlayFrom(order, start, source);
        RememberPlaylist(source);
    }

    /// <summary>Koleksiyonu baştan çalar; dosyası olmayan şarkıları atlar.</summary>
    /// <param name="source">Çalınan koleksiyon; sağ panelde "nereden çalınıyor" olarak gösterilir.</param>
    public void PlayAll(IReadOnlyList<Guid> order, bool isShuffled, QueueSource? source = null)
    {
        var playable = order.Where(playback.HasFile).ToList();
        if (playable.Count == 0)
        {
            notifications.ShowWarning(localization[order.Count == 0 ? "Collection_EmptyPlay" : "Collection_NoFiles"]);
            return;
        }

        var mode = isShuffled ? ShuffleMode.Random : ShuffleMode.Off;
        if (playback.Queue.Mode != mode)
        {
            playback.SetShuffle(mode);
        }

        playback.PlayFrom(playable, isShuffled ? playable[Random.Shared.Next(playable.Count)] : playable[0], source);
        RememberPlaylist(source);
    }

    /// <summary>Ana ekrandaki "Son dinlenen çalma listeleri" bölümü için listeyi tercihlerin başına yazar.</summary>
    private void RememberPlaylist(QueueSource? source)
    {
        if (source is { Kind: QueueSourceKind.Playlist, Id: { } id } && preferences.Current.Home.RecentPlaylists.FirstOrDefault() != id)
        {
            _ = preferences.UpdateAsync(current => current with { Home = current.Home.WithPlayedPlaylist(id) });
        }
    }

    /// <summary>Seçilen şarkıları çalan şarkının hemen arkasına ekler; ekrandaki sıraları korunur. Dosyası olmayanlar atlanır.</summary>
    public void PlayNext(IReadOnlyList<SongRow> songs)
    {
        // Sondan başlanır; ekrandaki sıra kuyrukta da korunur.
        if (songs.Where(song => song.CanPlay).Reverse().Count(song => playback.PlayNext(song.Id)) is var count and > 0)
        {
            notifications.ShowInfo(Describe("Message_PlayNext", "Message_PlayNextMany", songs, count));
        }
    }

    /// <summary>Seçilen şarkıları sıranın sonuna ekler. Dosyası olmayanlar atlanır.</summary>
    public void Enqueue(IReadOnlyList<SongRow> songs)
    {
        if (songs.Where(song => song.CanPlay).Count(song => playback.Enqueue(song.Id)) is var count and > 0)
        {
            notifications.ShowInfo(Describe("Message_Enqueued", "Message_EnqueuedMany", songs, count));
        }
    }

    /// <summary>Favorilere ekler veya çıkarır ve kısa bir bildirim gösterir.</summary>
    public Task SetFavoriteAsync(LibraryEntity target, IReadOnlyList<Guid> ids, bool isFavorite) => RunAsync(
        () => library.SetFavoriteAsync(target, ids, isFavorite),
        _ => localization[isFavorite ? "Message_FavoriteAdded" : "Message_FavoriteRemoved"]);

    /// <summary>
    /// Tek şarkı seçiliyse düzenleme formunu, birden çok şarkı seçiliyse toplu düzenleme penceresini açar.
    /// Kaydedilince "Geri al" düğmeli bildirim gösterilir.
    /// </summary>
    public async Task EditAsync(IReadOnlyList<Guid> ids)
    {
        if (ids.Count > 1)
        {
            var bulk = new BulkEditViewModel(library.Current, ids, localization, changes => SaveAsync(() => library.EditSongsAsync(ids, changes)));
            if (await dialogs.ShowAsync(bulk))
            {
                notifications.ShowUndo(localization.Format("Message_UpdatedMany", ids.Count));
            }

            return;
        }

        if (ids.Count == 0 || LibraryQueries.FindSong(library.Current, ids[0]) is not { } edited)
        {
            return;
        }

        var form = new SongFormViewModel(library.Current, edited, artwork, files, localization,
            (draft, image) => SaveAsync(() => artwork.ApplyAsync(image, id => library.UpdateSongAsync(ids[0], WithArtwork(draft, id)))));
        if (await dialogs.ShowAsync(form) && LibraryQueries.FindSong(library.Current, ids[0]) is { } saved)
        {
            notifications.ShowUndo(localization.Format("Message_Updated", saved.Song.Title));
        }
    }

    /// <summary>Onay sorduktan sonra seçilen şarkıları Çöp Kutusu'na taşır. Bildirimden geri alınabilir.</summary>
    public async Task TrashAsync(IReadOnlyList<SongRow> songs)
    {
        if (songs.Count == 0)
        {
            return;
        }

        // Onaylanan ve silinen kayıtlar aynı olsun diye kimlikler onaydan önce alınır.
        var ids = songs.Select(song => song.Id).ToList();
        var confirmed = await dialogs.ShowAsync(songs.Count == 1
            ? new ConfirmDialogViewModel(
                localization["Confirm_TrashTitle"],
                localization.Format("Confirm_TrashText", songs[0].Title, songs[0].Artist),
                localization["Library_Delete"])
            : new ConfirmDialogViewModel(
                localization.Format("Confirm_TrashManyTitle", songs.Count),
                localization["Confirm_TrashManyText"],
                localization["Library_Delete"]));
        if (confirmed)
        {
            await RunAsync(() => library.MoveToTrashAsync(LibraryEntity.Song, ids),
                result => Describe("Message_Trashed", "Message_TrashedMany", songs, result.Count));
        }
    }

    /// <summary>Şarkıları seçilen listeye ekler; liste seçilmediyse yeni liste oluşturma penceresini açar. Listede zaten olanlar atlanır ve bildirilir.</summary>
    public async Task AddToPlaylistAsync(IReadOnlyList<Guid> ids, Guid? playlistId)
    {
        if (playlistId is { } id)
        {
            if (AreInPlaylist(ids, id))
            {
                // Eklenecek bir şey yok: "Geri al" düğmeli onay yerine neden eklenmediği söylenir.
                notifications.ShowWarning(localization.Format(ids.Count == 1 ? "Message_AlreadyInPlaylist" : "Message_AllInPlaylist", NameOf(AppPage.Playlist, id)));
                return;
            }

            await RunAsync(() => library.AddToPlaylistAsync(id, ids), result => result.Skipped > 0
                ? localization.Format("Message_AddedToPlaylistSkipped", result.Count, NameOf(AppPage.Playlist, id), result.Skipped)
                : localization.Format("Message_AddedToCollection", result.Count, NameOf(AppPage.Playlist, id)));
        }
        else
        {
            await CreateAsync(AppPage.Playlist, ids);
        }
    }

    /// <summary>Şarkıların hepsi zaten bu çalma listesinde mi?</summary>
    public bool AreInPlaylist(IReadOnlyList<Guid> ids, Guid playlistId)
    {
        var songs = LibraryIndex.Of(library.Current).TracksOfPlaylist(playlistId).Select(track => track.SongId).ToHashSet();
        return ids.All(songs.Contains);
    }

    /// <summary>Şarkıları seçilen albüme ekler; albüm seçilmediyse yeni albüm oluşturma penceresini açar.</summary>
    public async Task AddToAlbumAsync(IReadOnlyList<Guid> ids, Guid? albumId)
    {
        if (albumId is { } id)
        {
            await RunAsync(() => library.AddToAlbumAsync(id, ids),
                result => localization.Format("Message_AddedToCollection", result.Count, NameOf(AppPage.Album, id)));
        }
        else
        {
            await CreateAsync(AppPage.Album, ids);
        }
    }

    /// <summary>Şarkıları albümlerinden çıkarır; şarkılar kütüphanede kalır.</summary>
    public Task RemoveFromAlbumAsync(IReadOnlyList<Guid> ids) => RunAsync(
        () => library.RemoveFromAlbumAsync(ids), result => localization.Format("Message_RemovedFromCollection", result.Count));

    /// <summary>Şarkıları listeden çıkarır; şarkılar kütüphanede kalır.</summary>
    public Task RemoveFromPlaylistAsync(Guid playlistId, IReadOnlyList<Guid> ids) => RunAsync(
        () => library.RemoveFromPlaylistAsync(playlistId, ids),
        result => localization.Format("Message_RemovedFromCollection", result.Count));

    /// <summary>Yeni albüm veya liste formu; seçili şarkılar varsa içine eklenir.</summary>
    /// <returns>Oluşturulduysa kimliği.</returns>
    public async Task<Guid?> CreateAsync(AppPage kind, IReadOnlyList<Guid>? songs = null)
    {
        Guid? created = null;
        var form = new CollectionFormViewModel(kind, existing: null, artwork, files, localization, async (draft, image) =>
        {
            var result = await SaveAsync(() => artwork.ApplyAsync(image, id =>
            {
                var complete = id is null ? draft : draft with { Artwork = new(id) };
                return kind == AppPage.Album ? library.AddAlbumAsync(complete, songs) : library.AddPlaylistAsync(complete, songs);
            }));
            created = result.Id;
            return result;
        });
        if (!await dialogs.ShowAsync(form) || created is not { } newId)
        {
            return null;
        }

        notifications.ShowUndo(localization.Format("Message_Created", NameOf(kind, newId)));
        return newId;
    }

    /// <summary>Şarkının bütün bilgilerini gösteren sayfayı açar.</summary>
    public void OpenSong(Guid songId) => navigation.OpenDetail(AppPage.Song, songId);

    /// <summary>Şarkının birincil sanatçısının sayfasını açar.</summary>
    public void OpenArtist(Guid songId) =>
        navigation.OpenDetail(AppPage.Artist, LibraryIndex.Of(library.Current).PrimaryArtistOf(songId).Id);

    public void OpenAlbum(Guid songId)
    {
        if (LibraryIndex.Of(library.Current).AlbumOf(songId) is { } album)
        {
            navigation.OpenDetail(AppPage.Album, album.Id);
        }
    }

    /// <summary>Kütüphane değişikliğini çalıştırır; başarılıysa geri alınabilir bildirim, değilse anlaşılır hata mesajı gösterir.</summary>
    public Task<bool> RunAsync(Func<Task<LibraryResult>> change, Func<LibraryResult, string> describe) => runner.RunAsync(change, describe);

    /// <summary>Form kaydı için kütüphane değişikliğini çalıştırır; sonucu forma döner, form hatayı kendi alanlarında gösterir.</summary>
    public Task<LibraryResult> SaveAsync(Func<Task<LibraryResult>> change) => runner.SaveAsync(change);

    public void NotifyUpdated(string name) => notifications.ShowUndo(localization.Format("Message_Updated", name));

    private static SongDraft WithArtwork(SongDraft draft, Guid? imageId) => imageId is null
        ? draft
        : draft with { Details = draft.Details with { Artwork = new(imageId) } };

    private string NameOf(AppPage kind, Guid id)
    {
        var index = LibraryIndex.Of(library.Current);
        return kind == AppPage.Album ? index.Albums[id].Title : index.Playlists[id].Name;
    }

    private string Describe(string singleKey, string manyKey, IReadOnlyList<SongRow> songs, int count) =>
        songs.Count == 1 ? localization.Format(singleKey, songs[0].Title) : localization.Format(manyKey, count);
}
