using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Ayarlardaki özel tür satırı; ad yerinde düzenlenir.</summary>
public sealed partial class GenreRow(Genre genre) : ObservableObject
{
    public Guid Id { get; } = genre.Id;

    [ObservableProperty]
    public partial string? Name { get; set; } = genre.Name;

    [ObservableProperty]
    public partial string? EnglishName { get; set; } = genre.EnglishName;
}

/// <summary>Özel türler. Yerleşik türler sabittir ve burada görünmez (Belge 01 §8.1).</summary>
public sealed partial class GenreSettingsViewModel : ObservableObject
{
    private readonly LibraryService _library;
    private readonly SongActions _songs;
    private readonly DialogService _dialogs;
    private readonly LocalizationService _localization;

    public GenreSettingsViewModel(LibraryService library, SongActions songs, DialogService dialogs, LocalizationService localization)
    {
        _library = library;
        _songs = songs;
        _dialogs = dialogs;
        _localization = localization;
        _library.Changed += (_, _) => Refresh();
        Refresh();
    }

    [ObservableProperty]
    public partial IReadOnlyList<GenreRow> Genres { get; private set; } = [];

    [ObservableProperty]
    public partial string? NewName { get; set; } = "";

    [ObservableProperty]
    public partial string? NewEnglishName { get; set; } = "";

    [RelayCommand]
    private async Task AddAsync()
    {
        var name = NewName?.Trim() ?? "";
        if (await _songs.RunAsync(() => _library.SaveGenreAsync(null, name, NewEnglishName), _ => _localization.Format("Message_Created", name)))
        {
            (NewName, NewEnglishName) = ("", "");
        }
    }

    [RelayCommand]
    private Task SaveAsync(GenreRow row) => _songs.RunAsync(
        () => _library.SaveGenreAsync(row.Id, row.Name, row.EnglishName), _ => _localization.Format("Message_Updated", row.Name!.Trim()));

    [RelayCommand]
    private async Task DeleteAsync(GenreRow row)
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_DeleteGenreTitle"],
            _localization.Format("Confirm_DeleteGenreText", row.Name ?? ""),
            _localization["Library_Delete"])))
        {
            await _songs.RunAsync(() => _library.DeleteGenreAsync(row.Id), _ => _localization.Format("Message_Deleted", row.Name ?? ""));
        }
    }

    private void Refresh()
    {
        var custom = _library.Current.Genres.Where(genre => !GenreCatalog.Contains(genre.Id))
            .OrderBy(genre => genre.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        // Başka bir değişiklik, yazılmakta olan adı silmesin.
        if (!custom.Select(genre => (genre.Id, genre.LastModifiedAt)).SequenceEqual(_shown))
        {
            _shown = [.. custom.Select(genre => (genre.Id, genre.LastModifiedAt))];
            Genres = [.. custom.Select(genre => new GenreRow(genre))];
        }
    }

    private List<(Guid Id, DateTimeOffset ModifiedAt)> _shown = [];
}
