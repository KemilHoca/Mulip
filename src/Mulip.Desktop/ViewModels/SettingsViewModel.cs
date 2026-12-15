using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed partial class SettingsViewModel : PageViewModel
{
    private readonly PreferencesService _preferences;
    private readonly LocalizationService _localization;
    private readonly DemoResetFlow _demoReset;

    public SettingsViewModel(
        PreferencesService preferences, LocalizationService localization, DemoResetFlow demoReset)
    {
        _preferences = preferences;
        _localization = localization;
        _demoReset = demoReset;
    }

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
