using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Yardım sayfası: internetsiz kılavuz, kısayollar, sık sorulanlar ve ipuçları.</summary>
public sealed partial class HelpViewModel : PageViewModel, IDisposable
{
    private readonly LocalizationService _localization;
    private readonly PreferencesService _preferences;
    private readonly NotificationService _notifications;
    private readonly HintsViewModel _hints;
    private IReadOnlyList<HelpSection> _guide;

    public HelpViewModel(
        LocalizationService localization, PreferencesService preferences, NotificationService notifications, HintsViewModel hints)
    {
        (_localization, _preferences, _notifications, _hints) = (localization, preferences, notifications, hints);
        _guide = HelpGuide.Read(localization.Language);
        _localization.LanguageChanged += OnLanguageChanged;
    }

    public void Dispose() => _localization.LanguageChanged -= OnLanguageChanged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Sections), nameof(HasNoMatch))]
    public partial string Query { get; set; } = "";

    /// <summary>Arama, başlıkta ve metinde Türkçe karaktere duyarsız yapılır; bulunan konular açık gelir.</summary>
    public IReadOnlyList<HelpSection> Sections
    {
        get
        {
            var query = SearchText.Fold(Query.Trim());
            return query.Length == 0 ? _guide :
            [
                .. _guide.Select(section => section with
                {
                    Topics =
                    [
                        .. section.Topics
                            .Where(topic => SearchText.Fold($"{topic.Title} {topic.PlainText}").Contains(query, StringComparison.Ordinal))
                            .Select(topic => topic with { IsOpen = true }),
                    ],
                }).Where(section => section.Topics.Count > 0),
            ];
        }
    }

    public bool HasNoMatch => Sections.Count == 0;

    public bool ShowsHints
    {
        get => _preferences.Current.ShowsHints;
        set
        {
            if (value != ShowsHints)
            {
                _ = _preferences.UpdateAsync(current => current with { ShowsHints = value });
                OnPropertyChanged();
            }
        }
    }

    [RelayCommand]
    private async Task RestartHintsAsync()
    {
        await _hints.RestartAsync();
        OnPropertyChanged(nameof(ShowsHints));
        _notifications.ShowInfo(_localization["Help_HintsRestarted"]);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _guide = HelpGuide.Read(_localization.Language);
        OnPropertyChanged(string.Empty);
    }
}
