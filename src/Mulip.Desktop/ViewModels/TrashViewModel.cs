using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed record TrashRow(Guid SongId, string Title, string Artist, string DeletedAt, string DaysLeft);

public sealed partial class TrashViewModel : PageViewModel, IDisposable
{
    private readonly LibraryService _library;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly LocalizationService _localization;
    private readonly TimeProvider _clock;

    public TrashViewModel(
        LibraryService library,
        DialogService dialogs,
        NotificationService notifications,
        LocalizationService localization,
        TimeProvider clock)
    {
        _library = library;
        _dialogs = dialogs;
        _notifications = notifications;
        _localization = localization;
        _clock = clock;

        _library.Changed += (_, _) => Refresh();
        _localization.LanguageChanged += OnLanguageChanged;
        Refresh();
    }

    public void Dispose() => _localization.LanguageChanged -= OnLanguageChanged;

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    /// <summary>En yeni silinen üsttedir.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyCanExecuteChangedFor(nameof(EmptyTrashCommand))]
    public partial IReadOnlyList<TrashRow> Items { get; private set; } = [];

    public bool IsEmpty => Items.Count == 0;

    private bool HasItems => !IsEmpty;

    [RelayCommand]
    private async Task RestoreAsync(TrashRow row)
    {
        var result = await _library.RestoreAsync(row.SongId);
        await ReportAsync(result, result.ArtistWasMissing ? "Message_RestoredUnknown" : "Message_Restored", row.Title);
    }

    [RelayCommand]
    private async Task DeletePermanentlyAsync(TrashRow row)
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_DeleteTitle"],
            _localization.Format("Confirm_DeleteText", row.Title),
            _localization["Trash_DeletePermanently"])))
        {
            await ReportAsync(await _library.DeletePermanentlyAsync(row.SongId), "Message_Deleted", row.Title);
        }
    }

    [RelayCommand(CanExecute = nameof(HasItems))]
    private async Task EmptyTrashAsync()
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_EmptyTitle"],
            _localization.Format("Confirm_EmptyText", Items.Count),
            _localization["Trash_EmptyAll"])))
        {
            await ReportAsync(await _library.EmptyTrashAsync(), "Message_TrashEmptied");
        }
    }

    private async Task ReportAsync(LibraryResult result, string successKey, params object[] arguments)
    {
        if (result.Succeeded)
        {
            _notifications.ShowInfo(_localization.Format(successKey, arguments));
            return;
        }

        if (result.Error == LibraryError.ChangedOutside)
        {
            await _library.LoadAsync();
        }

        _notifications.ShowError(_localization[$"Error_{result.Error}"]);
    }

    private void Refresh()
    {
        var now = _clock.GetUtcNow();
        Items = [.. _library.Current.Trash
            .OrderByDescending(item => item.DeletedAt)
            .Select(item => new TrashRow(
                item.Song.Id,
                item.Song.Title,
                _localization.NameOf(LibraryQueries.ArtistOf(_library.Current, item)),
                _localization.Format("Trash_DeletedAt", item.DeletedAt.ToLocalTime().ToString("g")),
                _localization.Format("Trash_DaysLeft", item.DaysLeft(now))))];
    }
}
