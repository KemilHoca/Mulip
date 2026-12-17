using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public interface IChoice
{
    string Label { get; }
}

/// <summary>Açılır listedeki seçenek. Dil değişince yalnız metni değişir.</summary>
public sealed record Choice<T>(T Value, string Label) : IChoice
{
    public override string ToString() => Label;
}

public sealed partial class SettingsViewModel : PageViewModel, IDisposable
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
        IntegrityViewModel integrity,
        GenreSettingsViewModel genres,
        SidePanelSettingsViewModel sidePanel,
        ListeningSettingsViewModel listening,
        OperationHistoryViewModel operations,
        AppearanceViewModel appearance,
        NotificationSettingsViewModel notices,
        ErrorReportsViewModel reports)
    {
        (Appearance, Notices, Reports) = (appearance, notices, reports);
        Operations = operations;
        Listening = listening;
        SidePanel = sidePanel;
        IsDemo = workspace.IsDemo;
        Account = account;
        Integrity = integrity;
        Genres = genres;
        _preferences = preferences;
        _localization = localization;
        _demoReset = demoReset;
        _localization.LanguageChanged += OnLanguageChanged;
    }

    public void Dispose() => _localization.LanguageChanged -= OnLanguageChanged;

    public bool IsDemo { get; }

    public AccountSettingsViewModel Account { get; }

    public IntegrityViewModel Integrity { get; }

    public GenreSettingsViewModel Genres { get; }

    public AppearanceViewModel Appearance { get; }

    public NotificationSettingsViewModel Notices { get; }

    public ErrorReportsViewModel Reports { get; }

    public OperationHistoryViewModel Operations { get; }

    public SidePanelSettingsViewModel SidePanel { get; }

    public ListeningSettingsViewModel Listening { get; }

    public IReadOnlyList<Choice<int>> Retentions => [.. TrashRules.RetentionChoices.Select(days => new Choice<int>(
        days, days == 0 ? _localization["Settings_RetentionUnlimited"] : _localization.Format("Settings_RetentionDays", days)))];

    public Choice<int>? Retention
    {
        get => Retentions.First(choice => choice.Value == _preferences.Current.TrashRetentionDays);
        set
        {
            if (value is not null && value.Value != _preferences.Current.TrashRetentionDays)
            {
                _ = _preferences.UpdateAsync(current => current with { TrashRetentionDays = value.Value });
                OnPropertyChanged();
            }
        }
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

    public IReadOnlyList<Choice<EqualizerPreset>> Presets =>
        [.. Enum.GetValues<EqualizerPreset>().Select(preset => new Choice<EqualizerPreset>(preset, _localization[$"Eq_{preset}"]))];

    public Choice<EqualizerPreset>? Preset
    {
        get => Presets.First(choice => choice.Value == Audio.Preset);
        set
        {
            if (value is not null)
            {
                // Özel ayar, o anda duyulan dengeden başlar.
                ChangeAudio(audio => audio with
                {
                    Preset = value.Value,
                    CustomGains = value.Value == EqualizerPreset.Custom && audio.CustomGains.IsFlat() ? audio.ActiveGains() : audio.CustomGains,
                });
            }
        }
    }

    public bool IsCustomEqualizer => Audio.Preset == EqualizerPreset.Custom;

    public double Bass
    {
        get => Audio.CustomGains.Bass;
        set => ChangeAudio(audio => audio with { CustomGains = audio.CustomGains with { Bass = Math.Round(value) } });
    }

    public double Mid
    {
        get => Audio.CustomGains.Mid;
        set => ChangeAudio(audio => audio with { CustomGains = audio.CustomGains with { Mid = Math.Round(value) } });
    }

    public double Treble
    {
        get => Audio.CustomGains.Treble;
        set => ChangeAudio(audio => audio with { CustomGains = audio.CustomGains with { Treble = Math.Round(value) } });
    }

    public string BassText => $"{Bass:+0;-0;0} dB";

    public string MidText => $"{Mid:+0;-0;0} dB";

    public string TrebleText => $"{Treble:+0;-0;0} dB";

    public double Crossfade
    {
        get => Audio.CrossfadeSeconds;
        set => ChangeAudio(audio => audio with { CrossfadeSeconds = (int)Math.Round(value) });
    }

    public string CrossfadeText => Audio.CrossfadeSeconds == 0
        ? _localization["Settings_CrossfadeOff"]
        : _localization.Format("Settings_CrossfadeSeconds", Audio.CrossfadeSeconds);

    public IReadOnlyList<Choice<NormalizationMode>> Normalizations =>
        [.. Enum.GetValues<NormalizationMode>().Select(mode => new Choice<NormalizationMode>(mode, _localization[$"Normalization_{mode}"]))];

    public Choice<NormalizationMode>? Normalization
    {
        get => Normalizations.First(choice => choice.Value == Audio.Normalization);
        set
        {
            if (value is not null)
            {
                ChangeAudio(audio => audio with { Normalization = value.Value });
            }
        }
    }

    public bool UsesArtworkBackground
    {
        get => _preferences.Current.UsesArtworkBackground;
        set
        {
            if (value != UsesArtworkBackground)
            {
                _ = _preferences.UpdateAsync(current => current with { UsesArtworkBackground = value });
                OnPropertyChanged();
            }
        }
    }

    public bool ClosesToTray
    {
        get => _preferences.Current.ClosesToTray;
        set
        {
            if (value != ClosesToTray)
            {
                _ = _preferences.UpdateAsync(current => current with { ClosesToTray = value });
                OnPropertyChanged();
            }
        }
    }

    private AudioSettings Audio => _preferences.Current.Audio;

    private void ChangeAudio(Func<AudioSettings, AudioSettings> change)
    {
        var changed = change(Audio);
        if (changed == Audio)
        {
            return;
        }

        _ = _preferences.UpdateAsync(current => current with { Audio = changed });
        foreach (var name in (string[])
            [
                nameof(Preset), nameof(IsCustomEqualizer), nameof(Bass), nameof(BassText), nameof(Mid), nameof(MidText),
                nameof(Treble), nameof(TrebleText), nameof(Crossfade), nameof(CrossfadeText), nameof(Normalization),
            ])
        {
            OnPropertyChanged(name);
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(Retentions));
        OnPropertyChanged(nameof(Retention));
        OnPropertyChanged(nameof(Presets));
        OnPropertyChanged(nameof(Preset));
        OnPropertyChanged(nameof(Normalizations));
        OnPropertyChanged(nameof(Normalization));
        OnPropertyChanged(nameof(CrossfadeText));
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
