using CommunityToolkit.Mvvm.Input;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <param name="IsOpen">En yeni sürümün notları açık gelir.</param>
public sealed record ReleaseNote(string Version, IReadOnlyList<HelpTopic> Topics, bool IsOpen);

/// <summary>Hakkında sayfası: sürüm, son iki sürümün notları, lisanslar ve bağlantılar (23.12.2026, 3. ve 8. madde).</summary>
public sealed partial class AboutViewModel : PageViewModel, IDisposable
{
    private readonly LocalizationService _localization;
    private readonly NotificationService _notifications;
    private readonly IExternalLinks _links;
    private readonly DialogService _dialogs;

    public AboutViewModel(LocalizationService localization, NotificationService notifications, IExternalLinks links, DialogService dialogs)
    {
        (_localization, _notifications, _links, _dialogs) = (localization, notifications, links, dialogs);
        Notes = ReadNotes();
        _localization.LanguageChanged += OnLanguageChanged;
    }

    public void Dispose() => _localization.LanguageChanged -= OnLanguageChanged;

    public string VersionText => _localization.Format("Help_Version", AppInfo.Version);

    public string Technology => _localization.Format(
        "Help_Technology", Environment.Version, typeof(Avalonia.Application).Assembly.GetName().Version!.ToString(3));

    /// <summary>Kısa notlar; ayrıntılısı ayrı pencerede (<see cref="ReleaseChangesViewModel"/>) ve GitHub'dadır.</summary>
    public IReadOnlyList<ReleaseNote> Notes { get; private set; }

    public bool HasContact => AppInfo.ContactEmail is not null;

    [RelayCommand]
    private Task OpenRepositoryAsync() => OpenAsync(AppInfo.Repository);

    [RelayCommand]
    private Task OpenNotesAsync() => OpenAsync(AppInfo.ReleaseNotes);

    [RelayCommand]
    private Task OpenDeveloperPageAsync() => OpenAsync(AppInfo.DeveloperPage);

    [RelayCommand]
    private Task ShowChangesAsync() => _dialogs.ShowAsync(new ReleaseChangesViewModel(_localization));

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

    private IReadOnlyList<ReleaseNote> ReadNotes() =>
        [.. HelpGuide.ReadNotes(_localization.Language).Select((section, index) => new ReleaseNote(section.Title, section.Topics, index == 0))];

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Notes = ReadNotes();
        OnPropertyChanged(string.Empty);
    }
}
