using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public enum MergeStage
{
    Working,

    /// <summary>Sonuç hesaplandı, hesaba henüz yazılmadı.</summary>
    Preview,
    Finished,
}

public sealed record MergeRow(string Name, string Total, string Changes);

/// <summary>Yedekle birleştirme: hesapla, göster, onay al, uygula ve raporu göster.</summary>
public sealed partial class MergeRunViewModel(
    BackupService backups, IBackupFile backup, LocalizationService localization, IFilePicker files) : LockedOperationViewModel(localization)
{
    private const int VisibleNames = 50;

    private TaskCompletionSource<bool> _answer = new();
    private string _reportText = "";

    public BackupError Error { get; private set; } = BackupError.Cancelled;

    /// <summary>Hesaba yazıldı mı?</summary>
    public bool IsApplied { get; private set; }

    public int ChangeCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorking), nameof(IsPreview), nameof(IsFinished))]
    public partial MergeStage Stage { get; private set; }

    public bool IsWorking => Stage == MergeStage.Working;

    public bool IsPreview => Stage == MergeStage.Preview;

    public bool IsFinished => Stage == MergeStage.Finished;

    public string Hint => Localization["Merge_RunningHint"];

    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows))]
    public partial IReadOnlyList<MergeRow> Rows { get; private set; } = [];

    public bool HasRows => Rows.Count > 0;

    /// <summary>Yedekte silindiği için buradan da silinecek veya çöpe taşınacak kayıtlar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDeleted))]
    public partial string? DeletedTitle { get; private set; }

    [ObservableProperty]
    public partial string DeletedNames { get; private set; } = "";

    public bool HasDeleted => DeletedTitle is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotes))]
    public partial string Notes { get; private set; } = "";

    public bool HasNotes => Notes.Length > 0;

    [ObservableProperty]
    public partial string? SaveStatus { get; private set; }

    public override async Task RunAsync(IAccount account)
    {
        using (backup)
        {
            Title = Localization["Merge_Preparing"];
            var prepared = await Track(backups.PrepareMergeAsync(account, backup, Cancellation));
            if (prepared.Value is not { } merge)
            {
                Error = prepared.Error;
                return;
            }

            Show(merge.Report, isApplied: false);
            if (merge.ChangesAccountFormat)
            {
                Notes = Notes.Length == 0 ? Localization["Merge_ChangesFormat"] : Localization["Merge_ChangesFormat"] + Environment.NewLine + Notes;
            }

            Title = Localization["Merge_PreviewTitle"];
            Stage = MergeStage.Preview;
            if (!await _answer.Task)
            {
                return;
            }

            Title = Localization["Merge_Running"];
            Stage = MergeStage.Working;
            Error = await Track(backups.ApplyMergeAsync(account, merge, ReportProgress(), Cancellation));
            if (Error != BackupError.None)
            {
                return;
            }

            IsApplied = true;
            ChangeCount = merge.Report.Counts.Sum(count => count.Added + count.Updated + count.Deleted + count.MovedToTrash);
            _answer = new();
            Show(merge.Report, isApplied: true);
            Title = Localization["Merge_FinishedTitle"];
            Stage = MergeStage.Finished;
        }

        await _answer.Task;
    }

    [RelayCommand]
    private void Apply() => _answer.TrySetResult(true);

    [RelayCommand]
    private void Decline() => _answer.TrySetResult(false);

    [RelayCommand]
    private void Finish() => _answer.TrySetResult(true);

    [RelayCommand]
    private async Task SaveReportAsync()
    {
        var saved = await files.SaveTextAsync(Localization["Merge_SaveReport"], Localization["Merge_ReportFile"], _reportText);
        SaveStatus = saved switch
        {
            true => Localization["Recovery_Saved"],
            false => Localization["Recovery_SaveFailed"],
            null => SaveStatus,
        };
    }

    private void Show(MergeReport report, bool isApplied)
    {
        var text = new MergeReportText(report, Localization, isApplied);
        Summary = text.Summary;
        Rows = text.Rows;
        DeletedTitle = text.RemovedNames.Count == 0 ? null : Localization[isApplied ? "Merge_Deleted" : "Merge_WillDelete"];
        DeletedNames = string.Join(Environment.NewLine, text.RemovedNames.Take(VisibleNames));
        if (text.RemovedNames.Count > VisibleNames)
        {
            DeletedNames += Environment.NewLine + Localization.Format("Merge_More", text.RemovedNames.Count - VisibleNames);
        }

        Notes = string.Join(Environment.NewLine, text.Notes);
        _reportText = text.ToFile(backup.AccountName, backup.CreatedAt);
    }
}
