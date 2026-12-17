using System.Runtime.CompilerServices;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Notifications;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed record NoticeRow(NoticeLevel Level, string Text, string Details)
{
    public bool IsInfo => Level == NoticeLevel.Info;

    public bool IsWarning => Level == NoticeLevel.Warning;

    public bool IsError => Level == NoticeLevel.Error;
}

/// <summary>Ayarlar'daki bildirim düzeyleri, sesleri ve 7 günlük bildirim geçmişi.</summary>
public sealed partial class NotificationSettingsViewModel : ObservableObject, IDisposable
{
    private readonly PreferencesService _preferences;
    private readonly NotificationLog _log;
    private readonly LocalizationService _localization;
    private readonly IInterfaceSounds _sounds;
    private NoticeLevel? _filter;

    public NotificationSettingsViewModel(
        PreferencesService preferences, NotificationLog log, LocalizationService localization, IInterfaceSounds sounds)
    {
        (_preferences, _log, _localization, _sounds) = (preferences, log, localization, sounds);
        _log.Changed += OnLogChanged;
        _localization.LanguageChanged += OnLanguageChanged;
    }

    public void Dispose()
    {
        _log.Changed -= OnLogChanged;
        _localization.LanguageChanged -= OnLanguageChanged;
    }

    public bool ShowsInfo
    {
        get => _preferences.Current.ShowsInfoNotices;
        set => Set(value, ShowsInfo, current => current with { ShowsInfoNotices = value });
    }

    public bool ShowsWarnings
    {
        get => _preferences.Current.ShowsWarningNotices;
        set => Set(value, ShowsWarnings, current => current with { ShowsWarningNotices = value });
    }

    public bool ShowsErrors
    {
        get => _preferences.Current.ShowsErrorNotices;
        set => Set(value, ShowsErrors, current => current with { ShowsErrorNotices = value });
    }

    public bool UsesSounds
    {
        get => _preferences.Current.UsesInterfaceSounds;
        set
        {
            if (Set(value, UsesSounds, current => current with { UsesInterfaceSounds = value }) && value)
            {
                TrySound();
            }
        }
    }

    public double SoundVolume
    {
        get => _preferences.Current.InterfaceSoundVolume;
        set
        {
            var volume = (int)Math.Round(value);
            if (Set(volume, _preferences.Current.InterfaceSoundVolume, current => current with { InterfaceSoundVolume = volume }))
            {
                OnPropertyChanged(nameof(SoundVolumeText));
            }
        }
    }

    public string SoundVolumeText => (_preferences.Current.InterfaceSoundVolume / 100.0).ToString("P0", _localization.Culture);

    [RelayCommand]
    private void TrySound() => _sounds.Play(NoticeLevel.Info, _preferences.Current.InterfaceSoundVolume);

    /// <summary>İlk seçenek bütün düzeyleri gösterir.</summary>
    public IReadOnlyList<Choice<NoticeLevel?>> Filters =>
    [
        new(null, _localization["Notices_All"]),
        .. Enum.GetValues<NoticeLevel>().Select(level => new Choice<NoticeLevel?>(level, _localization[$"Notices_{level}"])),
    ];

    public Choice<NoticeLevel?>? Filter
    {
        get => Filters.First(choice => choice.Value == _filter);
        set
        {
            if (value is not null && value.Value != _filter)
            {
                _filter = value.Value;
                OnPropertyChanged();
                RefreshRows();
            }
        }
    }

    public IReadOnlyList<NoticeRow> Rows =>
    [
        .. _log.Items
            .Select(item => (Item: item, Level: Enum.TryParse<NoticeLevel>(item.Level, out var level) ? level : NoticeLevel.Info))
            .Where(row => _filter is null || row.Level == _filter)
            .Select(row => new NoticeRow(
                row.Level, row.Item.Text, $"{row.Item.At.ToLocalTime().ToString("g", _localization.Culture)} · {_localization[$"Notices_{row.Level}"]}")),
    ];

    public bool IsEmpty => _log.Items.Count == 0;

    public bool HasNoMatch => !IsEmpty && Rows.Count == 0;

    [RelayCommand]
    private Task ClearAsync() => _log.ClearAsync();

    private bool Set<T>(T value, T current, Func<AppPreferences, AppPreferences> change, [CallerMemberName] string name = "")
    {
        if (Equals(value, current))
        {
            return false;
        }

        _ = _preferences.UpdateAsync(change);
        OnPropertyChanged(name);
        return true;
    }

    private void RefreshRows()
    {
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasNoMatch));
    }

    private void OnLogChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(RefreshRows);

    private void OnLanguageChanged(object? sender, EventArgs e) => OnPropertyChanged(string.Empty);
}
