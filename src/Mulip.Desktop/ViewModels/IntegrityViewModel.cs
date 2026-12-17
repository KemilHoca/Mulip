using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Integrity;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed record IntegrityReportRow(string Title, string Details);

/// <summary>Ayarlar sayfasındaki veri bütünlüğü bölümü.</summary>
public sealed partial class IntegrityViewModel : ObservableObject, IDisposable
{
    private const int VisibleReports = 10;

    private readonly IntegrityService _integrity;
    private readonly NotificationService _notifications;
    private readonly LocalizationService _localization;

    public IntegrityViewModel(IntegrityService integrity, NotificationService notifications, LocalizationService localization)
    {
        _integrity = integrity;
        _notifications = notifications;
        _localization = localization;
        _integrity.Changed += OnChanged;
        _localization.LanguageChanged += OnChanged;
    }

    public int OpenProblemCount => _integrity.History.OpenProblems.Count;

    public bool HasOpenProblems => OpenProblemCount > 0;

    public string StatusText => HasOpenProblems
        ? _localization.Format("Integrity_Open", OpenProblemCount)
        : _localization["Integrity_Clean"];

    public IReadOnlyList<string> OpenProblems => [.. _integrity.History.OpenProblems.Select(Describe)];

    public string LastCheckText => _integrity.History.LastFullCheckAt is { } at
        ? _localization.Format("Integrity_LastCheck", at.ToLocalTime().ToString("g"))
        : _localization["Integrity_NeverChecked"];

    public string CheckText => _localization[_integrity.IsChecking ? "Integrity_Checking" : "Integrity_Check"];

    public IReadOnlyList<IntegrityReportRow> Reports =>
    [
        .. _integrity.History.Reports.Take(VisibleReports).Select(report => new IntegrityReportRow(
            $"{report.At.ToLocalTime():g} · {_localization[$"Trigger_{report.Trigger}"]}",
            report.Findings.Count == 0
                ? _localization["Integrity_NoFindings"]
                : string.Join(Environment.NewLine, report.Findings.Select(Describe)))),
    ];

    private bool CanCheck => !_integrity.IsChecking;

    public void Dispose()
    {
        _integrity.Changed -= OnChanged;
        _localization.LanguageChanged -= OnChanged;
    }

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        if (await _integrity.CheckAsync(IntegrityTrigger.User) is null)
        {
            _notifications.ShowError(_localization["Integrity_Failed"], isImportant: true);
        }
        else if (HasOpenProblems)
        {
            _notifications.ShowError(StatusText, isImportant: true);
        }
        else
        {
            _notifications.ShowInfo(_localization["Integrity_Clean"]);
        }
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(string.Empty);
        CheckCommand.NotifyCanExecuteChanged();
    }

    private string Describe(IntegrityFinding finding) =>
        $"{_localization[$"Integrity_{finding.Problem}"]} ({finding.Subject}): {_localization[$"Action_{finding.Action}"]}";
}
