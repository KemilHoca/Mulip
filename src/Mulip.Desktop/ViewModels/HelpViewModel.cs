using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Yardım sayfası: internetsiz kılavuz, kısayollar, sık sorulanlar ve uygulama bilgisi.</summary>
public sealed partial class HelpViewModel : PageViewModel, IDisposable
{
    private readonly LocalizationService _localization;
    private readonly PreferencesService _preferences;
    private readonly NotificationService _notifications;
    private readonly HintsViewModel _hints;
    private readonly IExternalLinks _links;
    private readonly DialogService _dialogs;
    private IReadOnlyList<HelpSection> _guide;

    public HelpViewModel(
        LocalizationService localization, PreferencesService preferences, NotificationService notifications, HintsViewModel hints,
        IExternalLinks links, DialogService dialogs)
    {
        (_localization, _preferences, _notifications, _hints, _links, _dialogs) = (localization, preferences, notifications, hints, links, dialogs);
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

    public string VersionText => _localization.Format("Help_Version", AppInfo.Version);

    public string Technology => _localization.Format(
        "Help_Technology", Environment.Version, typeof(Avalonia.Application).Assembly.GetName().Version!.ToString(3));

    public bool HasContact => AppInfo.ContactEmail is not null;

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

    [RelayCommand]
    private Task OpenRepositoryAsync() => OpenAsync(AppInfo.Repository);

    [RelayCommand]
    private Task OpenDeveloperPageAsync() => OpenAsync(AppInfo.DeveloperPage);

    [RelayCommand]
    private Task ShowLicensesAsync() => _dialogs.ShowAsync(new LicensesViewModel(_localization));

    [RelayCommand]
    private Task SendMailAsync() => OpenAsync(new Uri($"mailto:{AppInfo.ContactEmail}"));

    private async Task OpenAsync(Uri address)
    {
        if (!await _links.OpenAsync(address))
        {
            _notifications.ShowWarning(_localization.Format("Help_LinkFailed", address));
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _guide = HelpGuide.Read(_localization.Language);
        OnPropertyChanged(string.Empty);
    }
}
