using System.Text;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Diagnostics;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed record ErrorReportRow(string Title, string Details);

/// <summary>Ayarlar'daki teknik hata kayıtları. Hiçbir şey kendiliğinden gönderilmez.</summary>
public sealed partial class ErrorReportsViewModel : ObservableObject, IDisposable
{
    private const int ShownFrames = 8;

    private readonly IErrorLog _log;
    private readonly LocalizationService _localization;
    private readonly NotificationService _notifications;
    private readonly IFilePicker _files;
    private readonly IExternalLinks _links;
    private IReadOnlyList<ErrorReport> _reports;

    public ErrorReportsViewModel(
        IErrorLog log, LocalizationService localization, NotificationService notifications, IFilePicker files, IExternalLinks links)
    {
        (_log, _localization, _notifications, _files, _links) = (log, localization, notifications, files, links);
        _reports = _log.Read();
        _log.Changed += OnChanged;
        _localization.LanguageChanged += OnChanged;
    }

    public void Dispose()
    {
        _log.Changed -= OnChanged;
        _localization.LanguageChanged -= OnChanged;
    }

    public bool IsEmpty => _reports.Count == 0;

    public string Summary => _localization.Format("Reports_Count", _reports.Count);

    public IReadOnlyList<ErrorReportRow> Rows =>
    [
        .. _reports.Select(report => new ErrorReportRow(
            $"{report.At.ToLocalTime().ToString("g", _localization.Culture)} · {report.Place}{(report.Count > 1 ? $" ×{report.Count}" : "")}",
            string.Join(Environment.NewLine, [$"{string.Join(" → ", report.Types)} ({report.Code})", .. report.Frames.Take(ShownFrames)]))),
    ];

    /// <summary>İletişim adresi belirlenene kadar e-posta düğmesi görünmez.</summary>
    public bool CanSendMail => AppInfo.ContactEmail is not null;

    [RelayCommand]
    private async Task ExportAsync()
    {
        switch (await _files.SaveTextAsync(_localization["Reports_ExportTitle"], $"Mulip-{AppInfo.Version}-{_localization["Reports_FileName"]}", Describe(_reports)))
        {
            case true:
                _notifications.ShowInfo(_localization["Export_Done"]);
                break;
            case false:
                _notifications.ShowError(_localization["Export_Failed"], isImportant: true);
                break;
        }
    }

    [RelayCommand]
    private void Clear()
    {
        if (_log.Clear())
        {
            _notifications.ShowInfo(_localization["Reports_Cleared"]);
        }
        else
        {
            _notifications.ShowError(_localization["Reports_ClearFailed"]);
        }
    }

    /// <summary>E-posta uygulamasını açar; raporu kullanıcı kendisi ekler.</summary>
    [RelayCommand]
    private Task SendMailAsync() =>
        _links.OpenAsync(new Uri($"mailto:{AppInfo.ContactEmail}?subject={Uri.EscapeDataString($"Mulip {AppInfo.Version}")}"));

    internal static string Describe(IReadOnlyList<ErrorReport> reports)
    {
        var text = new StringBuilder();
        foreach (var report in reports)
        {
            text.AppendLine($"{report.At.UtcDateTime:yyyy-MM-dd HH:mm:ss}Z  Mulip {report.Version}  {report.System}")
                .AppendLine($"{report.Place}  {report.Code}  x{report.Count}")
                .AppendLine(string.Join(" -> ", report.Types));
            foreach (var frame in report.Frames)
            {
                text.AppendLine($"  {frame}");
            }

            text.AppendLine();
        }

        return text.ToString();
    }

    private void OnChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        _reports = _log.Read();
        OnPropertyChanged(string.Empty);
    });
}
