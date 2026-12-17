using Mulip.Application.Backup;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>Birleştirme raporunu seçili dilde yazar; ekran ve metin dosyası aynı sözcükleri kullanır.</summary>
public sealed class MergeReportText
{
    private readonly LocalizationService _localization;
    private readonly MergeReport _report;
    private readonly bool _isApplied;

    public MergeReportText(MergeReport report, LocalizationService localization, bool isApplied)
    {
        (_report, _localization, _isApplied) = (report, localization, isApplied);
        Rows = [.. report.Counts.Where(IsChanged).Select(ToRow)];
        RemovedNames =
        [
            .. report.Deleted.Select(item => localization.Format("Merge_NameDeleted", Name(item.Category), item.Name)),
            .. report.MovedToTrash.Select(item => localization.Format("Merge_NameTrashed", Name(item.Category), item.Name)),
        ];
        Notes = [.. Conflicts()];
        Summary = !report.HasChanges ? localization["Merge_NoChanges"]
            : localization.Format(isApplied ? "Merge_SummaryDone" : "Merge_Summary",
                report.Counts.Sum(count => count.Added), report.Counts.Sum(count => count.Updated),
                report.Counts.Sum(count => count.Deleted), report.Counts.Sum(count => count.MovedToTrash));
    }

    public string Summary { get; }

    /// <summary>Yalnız bir şey değişen veya bildirilecek durumu olan satırlar.</summary>
    public IReadOnlyList<MergeRow> Rows { get; }

    public IReadOnlyList<string> RemovedNames { get; }

    public IReadOnlyList<string> Notes { get; }

    public string ToFile(string account, DateTimeOffset backupDate)
    {
        var lines = new List<string>
        {
            _localization[_isApplied ? "Merge_FinishedTitle" : "Merge_PreviewTitle"],
            _localization.Format("Merge_ReportSource", account, backupDate.ToLocalTime().ToString("g", _localization.Culture)),
            _localization.Format("Merge_ReportDate", DateTimeOffset.Now.ToString("g", _localization.Culture)),
            "",
            Summary,
            "",
        };
        lines.AddRange(_report.Counts.Select(ToRow).Select(row => $"{row.Name}: {row.Total}; {row.Changes}"));
        AddSection(RemovedNames);
        AddSection(Notes);
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;

        void AddSection(IReadOnlyList<string> section)
        {
            if (section.Count > 0)
            {
                lines.Add("");
                lines.AddRange(section);
            }
        }
    }

    private string Name(MergeCategory category) => _localization[$"Merge_{category}"];

    private static bool IsChanged(MergeCount count) =>
        count.Added + count.Updated + count.Deleted + count.MovedToTrash + count.DeletionKept + count.Conflicts + count.Failed > 0;

    private MergeRow ToRow(MergeCount count)
    {
        var parts = new (string Key, int Value)[]
        {
            ("Merge_AddedCount", count.Added), ("Merge_UpdatedCount", count.Updated), ("Merge_DeletedCount", count.Deleted),
            ("Merge_TrashedCount", count.MovedToTrash), ("Merge_KeptCount", count.DeletionKept),
            ("Merge_ConflictCount", count.Conflicts), ("Merge_FailedCount", count.Failed), ("Merge_UnchangedCount", count.Unchanged),
        }.Where(part => part.Value > 0).Select(part => _localization.Format(part.Key, part.Value)).ToList();
        return new MergeRow(
            Name(count.Category), _localization.Format("Merge_Total", count.Before, count.After),
            parts.Count == 0 ? _localization["Merge_Empty"] : string.Join(", ", parts));
    }

    /// <summary>Ayarların teknik adları kullanıcıya bir şey söylemez; yalnız sayıları yazılır.</summary>
    private IEnumerable<string> Conflicts() => _report.Conflicts.GroupBy(conflict => (conflict.Category, conflict.Reason)).Select(group =>
    {
        var names = group.Key.Category == MergeCategory.Settings
            ? []
            : group.Select(conflict => conflict.Name).OfType<string>().Where(name => name.Length > 0).ToList();
        var text = _localization.Format($"Merge_Reason{group.Key.Reason}", Name(group.Key.Category), group.Count());
        return names.Count == 0 ? text : $"{text} ({string.Join(", ", names)})";
    });
}
