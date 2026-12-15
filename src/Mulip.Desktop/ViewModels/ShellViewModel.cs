using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Ana pencere iskeletinin durumu: menü, etkin sayfa, sağ panel ve bildirim satırı.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    /// <summary>Pencere bundan dar olduğunda sağ panel içeriğe yer açmak için gizlenir.</summary>
    public const double SidePanelMinWindowWidth = 1000;

    private readonly PreferencesService _preferences;
    private readonly NavigationService _navigation;
    private readonly LocalizationService _localization;
    private readonly LibraryViewModel _library;
    private readonly TrashViewModel _trash;
    private readonly SettingsViewModel _settings;
    private bool _isNoticeDismissed;

    public ShellViewModel(
        PreferencesService preferences,
        NavigationService navigation,
        LocalizationService localization,
        LibraryViewModel library,
        TrashViewModel trash,
        SettingsViewModel settings,
        DialogService dialogs,
        NotificationService notifications)
    {
        _preferences = preferences;
        _navigation = navigation;
        _localization = localization;
        _library = library;
        _trash = trash;
        _settings = settings;
        Dialogs = dialogs;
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
        _localization.LanguageChanged += (_, _) =>
        {
            RefreshNavigationItems();
            OnPropertyChanged(nameof(Notice));
            OnPropertyChanged(nameof(SidePanelToggleToolTip));
        };
        _preferences.ProblemChanged += (_, _) =>
        {
            _isNoticeDismissed = false;
            OnPropertyChanged(nameof(Notice));
        };
    }

    public IReadOnlyList<NavigationItemViewModel> NavigationItems { get; } =
    [
        new(AppPage.Library, "Nav_Library"),
        new(AppPage.Trash, "Nav_Trash"),
        new(AppPage.Settings, "Nav_Settings"),
    ];

    public DialogService Dialogs { get; }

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
        AppPage.Trash => _trash,
        AppPage.Settings => _settings,
        _ => _library,
    };

    [ObservableProperty]
    public partial bool IsNavigationExpanded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSidePanelVisible))]
    public partial bool IsSidePanelOpen { get; private set; }

    [ObservableProperty]
    public partial double SidePanelWidth { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSidePanelVisible), nameof(SidePanelToggleToolTip))]
    [NotifyCanExecuteChangedFor(nameof(ToggleSidePanelCommand))]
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

    [RelayCommand]
    private void DismissNotification() => Notifications.Dismiss();

    [RelayCommand]
    private void DismissNotice()
    {
        _isNoticeDismissed = true;
        OnPropertyChanged(nameof(Notice));
    }

    private void RefreshNavigationItems()
    {
        foreach (var item in NavigationItems)
        {
            item.RefreshTitle(_localization);
            item.IsExpanded = IsNavigationExpanded;
        }
    }
}
