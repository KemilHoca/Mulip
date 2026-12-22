using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Arayüz testleri balonları kapatır; üründe her zaman açıktır.</summary>
public sealed class HintOptions
{
    public bool IsEnabled { get; init; } = true;
}

/// <param name="Key">Metnin anahtarı, <c>Hint_</c> önekiyle.</param>
/// <param name="Target">İşaret edilecek denetimin adı; ekranda yoksa balon ortada durur.</param>
public sealed record HintStep(string Key, string Target);

/// <param name="Page">Bu sayfa ilk açıldığında gösterilir; boşsa ilk şarkı çalınca.</param>
public sealed record Hint(string Id, AppPage? Page, IReadOnlyList<HintStep> Steps);

/// <summary>
/// Bir özellik ilk kullanıldığında açılan yardım balonları (Belge 04 §17). Balonun yalnız görünmesi onu "görüldü" yapmaz;
/// kullanıcı bitirince veya atlayınca kaydedilir. Kapatılan balon bu oturumda yeniden açılmaz, sonraki açılışta yine gelir.
/// </summary>
public sealed partial class HintsViewModel : ObservableObject, IDisposable
{
    public static IReadOnlyList<Hint> All { get; } =
    [
        new("home", AppPage.Home, [new("Home1", "NavigationList"), new("Home2", "PlayerBar"), new("Home3", "CustomizeHome")]),
        new("library", AppPage.Library, [new("Library1", "AddSong"), new("Library2", "SearchBox"), new("Library3", "SongList")]),
        new("playlists", AppPage.Playlists, [new("Playlists1", "AddCollection"), new("Playlists2", "Cards")]),
        new("import", AppPage.Import, [new("Import1", "PickFiles"), new("Import2", "ApproveAll")]),
        new("mix", AppPage.Mix, [new("Mix1", "StartMix"), new("Mix2", "GenreGraph")]),
        new("statistics", AppPage.Statistics, [new("Statistics1", "StatsPeriod"), new("Statistics2", "AddGoal")]),
        new("trash", AppPage.Trash, [new("Trash1", "TrashList")]),
        new("player", null, [new("Player1", "Shuffle"), new("Player2", "SidePanelToggle"), new("Player3", "SleepTimer")]),
    ];

    private readonly HashSet<string> _closed = [];
    private readonly HintOptions _options;
    private readonly PreferencesService _preferences;
    private readonly NavigationService _navigation;
    private readonly LocalizationService _localization;
    private readonly DialogService _dialogs;
    private readonly LibraryViewModel _library;
    private readonly PlayerViewModel _player;
    private Hint? _hint;
    private int _step;

    public HintsViewModel(
        HintOptions options, PreferencesService preferences, NavigationService navigation, LocalizationService localization,
        DialogService dialogs, LibraryViewModel library, PlayerViewModel player)
    {
        (_options, _preferences, _navigation, _localization) = (options, preferences, navigation, localization);
        (_dialogs, _library, _player) = (dialogs, library, player);
        _navigation.CurrentPageChanged += OnChanged;
        _preferences.Changed += OnChanged;
        _localization.LanguageChanged += OnLanguageChanged;
        _dialogs.PropertyChanged += OnStateChanged;
        _library.PropertyChanged += OnStateChanged;
        _player.PropertyChanged += OnStateChanged;
    }

    public void Dispose()
    {
        _navigation.CurrentPageChanged -= OnChanged;
        _preferences.Changed -= OnChanged;
        _localization.LanguageChanged -= OnLanguageChanged;
        _dialogs.PropertyChanged -= OnStateChanged;
        _library.PropertyChanged -= OnStateChanged;
        _player.PropertyChanged -= OnStateChanged;
    }

    /// <summary>Görünüm yalnız balon açıkken kurulur.</summary>
    public HintsViewModel? Shown => _hint is null ? null : this;

    public string Target => _hint?.Steps[_step].Target ?? "";

    public string Title => _hint is null ? "" : _localization[$"Hint_{_hint.Steps[_step].Key}Title"];

    public string Text => _hint is null ? "" : _localization[$"Hint_{_hint.Steps[_step].Key}"];

    public string Progress => _hint is null ? "" : $"{_step + 1} / {_hint.Steps.Count}";

    public string NextText => _localization[IsLastStep ? "Hint_Finish" : "Hint_Next"];

    /// <summary>Son adımda "Atla", "Bitir" ile aynı işi yapacağı için görünmez.</summary>
    public bool CanSkip => !IsLastStep;

    private bool IsLastStep => _hint is null || _step == _hint.Steps.Count - 1;

    [RelayCommand]
    private Task NextAsync()
    {
        if (IsLastStep)
        {
            return SkipAsync();
        }

        _step++;
        Refresh();
        return Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back()
    {
        _step--;
        Refresh();
    }

    private bool CanGoBack() => _hint is not null && _step > 0;

    /// <summary>Bu özelliğin balonlarını bir daha göstermez.</summary>
    [RelayCommand]
    private Task SkipAsync()
    {
        if (_hint is not { } hint)
        {
            return Task.CompletedTask;
        }

        Hide();
        return _preferences.UpdateAsync(current => current.SeenHints.Contains(hint.Id)
            ? current
            : current with { SeenHints = [.. current.SeenHints, hint.Id] });
    }

    [RelayCommand]
    private void Close()
    {
        if (_hint is { } hint)
        {
            _closed.Add(hint.Id);
            Hide();
            Evaluate();
        }
    }

    public Task RestartAsync()
    {
        _closed.Clear();
        return _preferences.UpdateAsync(current => current with { SeenHints = [], ShowsHints = true });
    }

    private void Evaluate()
    {
        var canShow = _options.IsEnabled && _preferences.Current.ShowsHints && !_dialogs.IsOpen && !_library.IsLoading
            && !_library.HasProblem && !_player.IsFullScreen;
        if (_hint is { } open)
        {
            if (!canShow || (open.Page is { } page && page != _navigation.CurrentPage))
            {
                Hide();
            }
            else
            {
                return;
            }
        }

        if (canShow && All.FirstOrDefault(IsDue) is { } hint)
        {
            (_hint, _step) = (hint, 0);
            Refresh();
        }
    }

    private bool IsDue(Hint hint) =>
        (hint.Page is { } page ? page == _navigation.CurrentPage : _player.IsPlaying)
        && !_preferences.Current.SeenHints.Contains(hint.Id) && !_closed.Contains(hint.Id);

    private void Hide()
    {
        _hint = null;
        OnPropertyChanged(nameof(Shown));
    }

    private void Refresh()
    {
        OnPropertyChanged(string.Empty);
        BackCommand.NotifyCanExecuteChanged();
    }

    private void OnChanged(object? sender, EventArgs e) => Evaluate();

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DialogService.IsOpen) or nameof(LibraryViewModel.IsLoading) or nameof(PlayerViewModel.IsPlaying)
            or nameof(PlayerViewModel.IsFullScreen) or null or "")
        {
            Evaluate();
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();
}
