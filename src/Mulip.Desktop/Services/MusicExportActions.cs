using Mulip.Application.Export;
using Mulip.Application.Import;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>Şarkı, albüm, liste ve sanatçı menülerindeki "Dışa aktar".</summary>
public sealed class MusicExportActions(
    MusicExportService export, IMediaToolchain tools, DialogService dialogs, NotificationService notifications, LocalizationService localization, IFilePicker files)
{
    public bool IsAvailable => export.IsAvailable;

    /// <param name="name">ZIP için önerilen ad; tek şarkıda şarkının adı kullanılır.</param>
    public async Task RunAsync(IReadOnlyList<Guid> songs, string? name = null)
    {
        if (songs.Count == 0)
        {
            notifications.ShowWarning(localization["Collection_EmptyPlay"]);
            return;
        }

        var suggested = songs.Count == 1 ? export.NameOf(songs[0]) : ExportNames.Clean(name ?? localization["MusicExport_FileName"]);
        var dialog = new MusicExportViewModel(export, songs, suggested, tools.IsAvailable, files, localization);
        await dialogs.ShowAsync(dialog);
        if (dialog.Result is not { } result)
        {
            return;
        }

        if (result.Error == MusicExportError.Cancelled)
        {
            notifications.ShowInfo(localization["MusicExport_Cancelled"]);
        }
        else if (result.Error != MusicExportError.None)
        {
            var reason = result.Report?.Failures.Count > 0 ? $" {MusicExportText.Reason(result.Report.Failures[0], localization)}" : "";
            notifications.ShowError(localization[$"MusicExport_{result.Error}"] + reason);
        }
        else
        {
            Report(result.Report!, Path.GetFileName(dialog.Path!));
        }
    }

    private void Report(MusicExportReport report, string file)
    {
        if (report.Failures.Count > 0)
        {
            notifications.ShowWarning(localization.Format("MusicExport_Partial", report.Succeeded, report.Selected, file));
        }
        else if (report.Selected > 1)
        {
            notifications.ShowInfo(localization.Format("MusicExport_DoneMany", report.Succeeded, file));
        }
        else
        {
            // Tek dosyada rapor yoktur; yazılamayan bilgiler burada söylenir.
            var text = localization.Format("MusicExport_DoneOne", file);
            notifications.ShowInfo(report.MissingTags.Count == 0
                ? text
                : $"{text} {localization.Format("MusicExport_Missing", MusicExportText.Fields(report.MissingTags[0], localization))}");
        }
    }
}

/// <summary>ZIP içindeki raporun metni.</summary>
public static class MusicExportText
{
    public static string Describe(MusicExportReport report, LocalizationService localization)
    {
        var lines = new List<string>
        {
            localization["MusicExport_ReportTitle"],
            localization.Format("MusicExport_ReportDate", report.At.ToString("f", localization.Culture)),
            localization.Format("MusicExport_ReportFormat", report.Format.ToString().ToUpperInvariant()),
            localization.Format("MusicExport_ReportCounts", report.Selected, report.Succeeded, report.Failures.Count),
            localization.Format("MusicExport_ReportMusic", localization.Duration(report.Music)),
            localization.Format("MusicExport_ReportElapsed", localization.Duration(report.Elapsed)),
        };
        Add("MusicExport_ReportFailures", report.Failures.Select(item => $"- {item.Artist} - {item.Title}: {Reason(item, localization)}"));
        Add("MusicExport_ReportMissing", report.MissingTags.Select(item => $"- {item.Artist} - {item.Title}: {Fields(item, localization)}"));
        return string.Join("\r\n", lines) + "\r\n";

        void Add(string title, IEnumerable<string> items)
        {
            var section = items.ToList();
            if (section.Count > 0)
            {
                lines.AddRange(["", localization[title], .. section]);
            }
        }
    }

    public static string Reason(MusicExportFailure failure, LocalizationService localization) =>
        failure.Error is { } error ? localization[$"ImportError_{error}"] : localization["MusicExport_NoFile"];

    public static string Fields(MissingTags missing, LocalizationService localization) =>
        string.Join(", ", missing.Fields.Select(field => localization[$"MusicExport_Field{field}"]));
}
