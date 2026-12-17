using Mulip.Application.Library;
using Mulip.Application.Lyrics;
using Mulip.Application.Playback;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>Söz düzenleyicisini açar, sürümleri seçer, siler ve dışa aktarır.</summary>
public sealed class LyricsActions(
    LibraryService library,
    LyricsService lyrics,
    PlaybackService playback,
    DialogService dialogs,
    NotificationService notifications,
    LibraryRunner runner,
    IFilePicker files,
    LocalizationService localization)
{
    public string NameOf(LyricsVersion version) => version.Name.Length > 0 ? version.Name : localization["Lyrics_Original"];

    /// <summary>Şarkının seçili sürümünü düzenler; sözü yoksa yenisini açar.</summary>
    public Task EditSongAsync(Guid songId) => EditAsync(songId, LibraryIndex.Of(library.Current).ActiveLyricsOf(songId));

    /// <param name="version">Boşsa yeni sürüm.</param>
    public async Task EditAsync(Guid songId, LyricsVersion? version)
    {
        if (!LibraryIndex.Of(library.Current).Songs.TryGetValue(songId, out var song))
        {
            return;
        }

        var text = version is null ? LyricsText.Empty : await lyrics.ReadAsync(version);
        if (text is null)
        {
            // Okunamayan metin boş gibi açılsaydı kaydedince kaybolurdu.
            notifications.ShowError(localization["Lyrics_Unreadable"]);
            return;
        }

        var editor = new LyricsEditorViewModel(song, version, text, lyrics, playback, files, localization,
            draft => runner.SaveAsync(() => lyrics.SaveAsync(songId, version?.Id, draft)));
        if (await dialogs.ShowAsync(editor))
        {
            notifications.ShowUndo(localization.Format("Message_LyricsSaved", song.Title));
        }
    }

    public Task SelectAsync(Guid versionId) => runner.SaveAsync(() => library.SetActiveLyricsAsync(versionId));

    public async Task DeleteAsync(LyricsVersion version)
    {
        if (await dialogs.ShowAsync(new ConfirmDialogViewModel(
            localization["Confirm_TrashLyricsTitle"],
            localization.Format("Confirm_TrashLyricsText", NameOf(version)),
            localization["Library_Delete"])))
        {
            await runner.RunAsync(() => library.TrashLyricsAsync(version.Id), _ => localization.Format("Message_Trashed", NameOf(version)));
        }
    }

    public async Task ExportAsync(LyricsVersion version)
    {
        if (await lyrics.ReadAsync(version) is not { } text)
        {
            notifications.ShowError(localization["Lyrics_Unreadable"]);
            return;
        }

        var title = LibraryIndex.Of(library.Current).Songs[version.SongId].Title;
        var name = string.Concat(title.Select(letter => Path.GetInvalidFileNameChars().Contains(letter) ? '_' : letter));
        if (await files.PickLyricsTargetAsync(localization["Lyrics_Export"], name, text.IsSynced) is not { } path)
        {
            return;
        }

        if (await lyrics.ExportAsync(text, path))
        {
            notifications.ShowInfo(localization.Format("Message_LyricsExported", Path.GetFileName(path)));
        }
        else
        {
            notifications.ShowError(localization["Lyrics_ExportFailed"], isImportant: true);
        }
    }
}
