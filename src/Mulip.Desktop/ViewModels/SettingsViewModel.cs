using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed partial class SettingsViewModel : PageViewModel
{
    private readonly PreferencesService _preferences;
    private readonly LocalizationService _localization;
    private readonly DemoResetFlow _demoReset;

    public SettingsViewModel(
        IWorkspace workspace,
        PreferencesService preferences,
        LocalizationService localization,
        DemoResetFlow demoReset,
        AccountSettingsViewModel account,
        IntegrityViewModel integrity)
    {
        IsDemo = workspace.IsDemo;
        Account = account;
        Integrity = integrity;
        _preferences = preferences;
        _localization = localization;
        _demoReset = demoReset;
    }

    public bool IsDemo { get; }

    public AccountSettingsViewModel Account { get; }

    public IntegrityViewModel Integrity { get; }

    [RelayCommand]
    private Task ResetDemoAsync() => _demoReset.RunAsync();

    // Kayıt hataları PreferencesService.Problem üzerinden ana pencerede gösterilir.
    public ThemeMode Theme
    {
        get => _preferences.Current.Theme;
        set
        {
            if (value != Theme)
            {
                _ = _preferences.UpdateAsync(current => current with { Theme = value });
                OnPropertyChanged();
            }
        }
    }

    public bool ReduceMotion
    {
        get => _preferences.Current.ReduceMotion;
        set
        {
            if (value != ReduceMotion)
            {
                _ = _preferences.UpdateAsync(current => current with { ReduceMotion = value });
                OnPropertyChanged();
            }
        }
    }

    public UiLanguage Language
    {
        get => _localization.Language;
        set
        {
            if (value != Language)
            {
                _ = _preferences.UpdateAsync(current => current with { Language = value });
                OnPropertyChanged();
            }
        }
    }
}
