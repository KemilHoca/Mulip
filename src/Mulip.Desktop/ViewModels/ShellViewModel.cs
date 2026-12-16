using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Ana pencere iskeletinin durumu: menü, etkin sayfa, sağ panel ve bildirim satırı.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    /// <summary>Pencere bundan dar olduğunda sağ panel içeriğe yer açmak için gizlenir.</summary>
    public const double SidePanelMinWindowWidth = 1000;

    private const int QueueTab = 1;

    private readonly PreferencesService _preferences;
    private readonly NavigationService _navigation;
    private readonly LocalizationService _localization;
    private readonly WorkspaceHost _host;
    private bool _isNoticeDismissed;

    public ShellViewModel(
        PreferencesService preferences,
        NavigationService navigation,
        LocalizationService localization,
        LibraryViewModel library,
        ImportViewModel import,
        TrashViewModel trash,
        SettingsViewModel settings,
        PlayerViewModel player,
        NotificationService notifications,
        WorkspaceHost host)
    {
        _preferences = preferences;
        _navigation = navigation;
        _localization = localization;
        Library = library;
        Import = import;
        Trash = trash;
        Settings = settings;
        Player = player;
        _host = host;
        Notifications = notifications;

        IsNavigationExpanded = preferences.Current.IsNavigationExpanded;
        IsSidePanelOpen = preferences.Current.IsSidePanelOpen;
        SidePanelWidth = preferences.Current.SidePanelWidth;

        RefreshNavigationItems();

        _navigation.CurrentPageChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(SelectedNavigationItem));
            OnPropertyChanged(nameof(CurrentPage));
        };
        _localization.LanguageChanged += OnLanguageChanged;
        Settings.Account.ProfileChanged += (_, _) => OnPropertyChanged(nameof(WorkspaceName));
        Settings.Integrity.PropertyChanged += (_, _) => RefreshNavigationItems();
        _preferences.ProblemChanged += (_, _) =>
        {
            _isNoticeDismissed = false;
            OnPropertyChanged(nameof(Notice));
        };
    }

    public void Dispose() => _localization.LanguageChanged -= OnLanguageChanged;

    /// <summary>Açık hesabın adı veya demo alanı.</summary>
    public string WorkspaceName => Settings.Account.AccountName ?? _localization["Workspace_Demo"];

    public bool IsDemo => Settings.IsDemo;

    public string LeaveText => _localization[IsDemo ? "Shell_LeaveDemo" : "Shell_Lock"];

    public IReadOnlyList<NavigationItemViewModel> NavigationItems { get; } =
    [
        new(AppPage.Library, "Nav_Library"),
        new(AppPage.Import, "Nav_Import"),
        new(AppPage.Trash, "Nav_Trash"),
        new(AppPage.Settings, "Nav_Settings"),
    ];

    public LibraryViewModel Library { get; }

    public ImportViewModel Import { get; }

    public TrashViewModel Trash { get; }

    public SettingsViewModel Settings { get; }

    public PlayerViewModel Player { get; }

    public NotificationService Notifications { get; }

    public NavigationItemViewModel? SelectedNavigationItem
    {
        get => NavigationItems.First(item => item.Page == _navigation.CurrentPage);
        set
        {
            if (value is not null)
            {
                _navigation.NavigateTo(value.Page);
            }
        }
    }

    public PageViewModel CurrentPage => _navigation.CurrentPage switch
    {
        AppPage.Import => Import,
        AppPage.Trash => Trash,
        AppPage.Settings => Settings,
        _ => Library,
    };

    [ObservableProperty]
    public partial bool IsNavigationExpanded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSidePanelVisible))]
    public partial bool IsSidePanelOpen { get; private set; }

    /// <summary>Sağ panelin açık sekmesi: 0 Şimdi Çalıyor, 1 Kuyruk.</summary>
    [ObservableProperty]
    public partial int SidePanelTab { get; set; }

    [ObservableProperty]
    public partial double SidePanelWidth { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSidePanelVisible), nameof(SidePanelToggleToolTip))]
    [NotifyCanExecuteChangedFor(nameof(ToggleSidePanelCommand), nameof(ToggleQueueCommand))]
    public partial bool HasRoomForSidePanel { get; private set; } = true;

    public bool IsSidePanelVisible => IsSidePanelOpen && HasRoomForSidePanel;

    public string SidePanelToggleToolTip => _localization[HasRoomForSidePanel ? "Panel_Toggle" : "Panel_TooNarrow"];

    public string? Notice => _isNoticeDismissed ? null : _preferences.Problem switch
    {
        PreferencesProblem.CorruptFilePreserved => _localization["Notice_CorruptPreferences"],
        PreferencesProblem.Unavailable => _localization["Notice_PreferencesUnavailable"],
        PreferencesProblem.SaveFailed => _localization["Notice_SaveFailed"],
        _ => null,
    };

    public void OnWindowWidthChanged(double width) => HasRoomForSidePanel = width >= SidePanelMinWindowWidth;

    public void ResizeSidePanel(double change) => SidePanelWidth = Math.Clamp(
        SidePanelWidth + change, AppPreferences.MinSidePanelWidth, AppPreferences.MaxSidePanelWidth);

    public Task SaveSidePanelWidthAsync() =>
        _preferences.UpdateAsync(current => current with { SidePanelWidth = SidePanelWidth });

    /// <summary>Hesabı kilitler veya demo'dan çıkar; ikisi de karşılama ekranına döner.</summary>
    [RelayCommand]
    private Task LeaveAsync() => _host.CloseAsync();

    [RelayCommand]
    private Task ToggleNavigationAsync()
    {
        IsNavigationExpanded = !IsNavigationExpanded;
        RefreshNavigationItems();
        return _preferences.UpdateAsync(current => current with { IsNavigationExpanded = IsNavigationExpanded });
    }

    [RelayCommand(CanExecute = nameof(HasRoomForSidePanel))]
    private Task ToggleSidePanelAsync()
    {
        IsSidePanelOpen = !IsSidePanelOpen;
        return _preferences.UpdateAsync(current => current with { IsSidePanelOpen = IsSidePanelOpen });
    }

    /// <summary>Kuyruğu gösterir; zaten görünüyorsa paneli kapatır.</summary>
    [RelayCommand(CanExecute = nameof(HasRoomForSidePanel))]
    private Task ToggleQueueAsync()
    {
        var isShown = IsSidePanelOpen && SidePanelTab == QueueTab;
        SidePanelTab = QueueTab;
        return IsSidePanelOpen && !isShown ? Task.CompletedTask : ToggleSidePanelAsync();
    }

    [RelayCommand]
    private void DismissNotice()
    {
        _isNoticeDismissed = true;
        OnPropertyChanged(nameof(Notice));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshNavigationItems();
        OnPropertyChanged(nameof(Notice));
        OnPropertyChanged(nameof(SidePanelToggleToolTip));
        OnPropertyChanged(nameof(WorkspaceName));
        OnPropertyChanged(nameof(LeaveText));
    }

    private void RefreshNavigationItems()
    {
        foreach (var item in NavigationItems)
        {
            item.RefreshTitle(_localization);
            item.IsExpanded = IsNavigationExpanded;
            item.Badge = item.Page == AppPage.Settings ? Settings.Integrity.OpenProblemCount : 0;
        }
    }
}
