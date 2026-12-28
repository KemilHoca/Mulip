using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed record ImportFailureRow(string FileName, string Reason);

public sealed record ActiveImportRow(string Title, string Stage, double Percent);

/// <summary>İçe Aktar sayfası: dosya seçimi ve ön izleme, toplu düzenleme, onay, ilerleme ve sonuç.</summary>
public sealed partial class ImportViewModel : PageViewModel, IDisposable
{
    private readonly ImportService _import;
    private readonly ImportScanner _scanner;
    private readonly LibraryService _library;
    private readonly NavigationService _navigation;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly LocalizationService _localization;
    private readonly IFilePicker _files;
    private readonly FirstMediaNotice _notice;
    private readonly CancellationTokenSource _closing = new();
    private IReadOnlyList<ImportRowViewModel> _selected = [];

    /// <summary>Tümünü Onayla sırasında düzenleyici her satırda değil, bir kez yenilenir.</summary>
    private bool _isApprovingAll;

    public ImportViewModel(
        ImportService import,
        ImportScanner scanner,
        LibraryService library,
        NavigationService navigation,
        DialogService dialogs,
        NotificationService notifications,
        LocalizationService localization,
        IFilePicker files,
        FirstMediaNotice notice)
    {
        _import = import;
        _scanner = scanner;
        _library = library;
        _navigation = navigation;
        _dialogs = dialogs;
        _notifications = notifications;
        _localization = localization;
        _files = files;
        _notice = notice;
        _import.Changed += OnImportChanged;
        _localization.LanguageChanged += OnLanguageChanged;
        Rows.CollectionChanged += (_, _) => RefreshRows();
    }

    /// <summary>Kullanıcının verdiği sırada; bu sırayla aktarılır.</summary>
    public ObservableCollection<ImportRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(CanSelectFiles))]
    [NotifyCanExecuteChangedFor(nameof(PickFilesCommand), nameof(PickFolderCommand), nameof(StartCommand))]
    public partial bool IsScanning { get; private set; }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor))]
    public partial ImportEditorViewModel? Editor { get; private set; }

    public bool HasEditor => Editor is not null;

    public bool IsToolchainMissing => !_import.IsToolchainAvailable;

    public static string ToolchainCommand =>
        OperatingSystem.IsWindows() ? "powershell -ExecutionPolicy Bypass -File tools/ffmpeg/Get-FFmpeg.ps1"
        : OperatingSystem.IsMacOS() ? "bash tools/ffmpeg/build-macos.sh"
        : "bash tools/ffmpeg/get-ffmpeg-linux.sh";

    public bool IsSelecting => _import is { IsToolchainAvailable: true, State: ImportState.Idle };

    public bool CanSelectFiles => IsSelecting && !IsScanning;

    public bool IsEmpty => IsSelecting && Rows.Count == 0 && !IsScanning;

    public bool HasRows => IsSelecting && Rows.Count > 0;

    public bool IsRunning => _import.State is ImportState.Running or ImportState.Stopping;

    public bool IsPaused => _import.State == ImportState.Paused;

    public bool IsFinished => _import.State == ImportState.Finished;

    public bool HasSession => _import.Session is not null;

    public string ApprovedText
    {
        get
        {
            var approved = Rows.Where(row => row.IsApproved).ToList();
            return _localization.Format(
                "Import_Approved", approved.Count, Rows.Count, AudioText.Size(approved.Sum(row => row.Candidate.EstimatedBytes)));
        }
    }

    public string ApproveAllText => _localization[AreAllApproved ? "Import_UnapproveAll" : "Import_ApproveAll"];

    public double TotalPercent
    {
        get
        {
            if (_import.Session is not { Items.Count: > 0 } session)
            {
                return 0;
            }

            var done = session.Items.Count - session.Count(ImportItemStatus.Pending) + _import.Active.Sum(active => active.Progress * 0.95);
            return Math.Min(100, done * 100 / session.Items.Count);
        }
    }

    public string CountsText => _import.Session is { } session
        ? _localization.Format("Import_Counts",
            session.Count(ImportItemStatus.Completed), session.Count(ImportItemStatus.Failed), session.Count(ImportItemStatus.Pending))
        : "";

    public string StatusText => _import.State switch
    {
        ImportState.Stopping => _localization["Import_Stopping"],
        ImportState.Running when _import.Active.Count == 0 => _localization["Import_MeasuringAlbums"],
        _ => _localization["Import_Running"],
    };

    public bool CanStop => _import.State == ImportState.Running;

    public IReadOnlyList<ActiveImportRow> ActiveItems =>
        [.. _import.Active.Select(active => new ActiveImportRow(
            active.Title, _localization[$"ImportStage_{active.Stage}"], active.Progress * 100))];

    public IReadOnlyList<ImportFailureRow> Failures =>
        [.. (_import.Session?.Items ?? []).Where(item => item.Status == ImportItemStatus.Failed).Select(item => new ImportFailureRow(
            Path.GetFileName(item.SourcePath), _localization[$"ImportError_{item.Error}"]))];

    public bool HasFailures => Failures.Count > 0;

    private bool AreAllApproved => Rows.Count > 0 && Rows.All(row => row.IsApproved);

    private bool CanStart => CanSelectFiles && Rows.Any(row => row.IsApproved);

    public void Dispose()
    {
        _closing.Cancel();
        _import.Changed -= OnImportChanged;
        _localization.LanguageChanged -= OnLanguageChanged;
    }

    /// <summary>Seçilen veya pencereye bırakılan dosya ve klasörleri ön izlemeye ekler.</summary>
    public async Task AddAsync(IReadOnlyList<string> paths)
    {
        if (!CanSelectFiles || paths.Count == 0)
        {
            return;
        }

        IsScanning = true;
        Message = _localization["Import_Scanning"];
        try
        {
            var progress = new Progress<(int Done, int Total)>(value =>
            {
                if (IsScanning)
                {
                    Message = _localization.Format("Import_ScanProgress", value.Done, value.Total);
                }
            });
            var result = await _scanner.ScanAsync(
                paths, [.. Rows.Select(row => row.Candidate.Item.SourcePath)], progress, _closing.Token);
            IsScanning = false;
            foreach (var candidate in result.Candidates)
            {
                var row = new ImportRowViewModel(candidate, _localization);
                row.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName is nameof(ImportRowViewModel.IsApproved) && !_isApprovingAll)
                    {
                        RefreshRows();
                        RefreshEditor();
                    }
                };
                Rows.Add(row);
            }

            WarnAboutArtists();
            Message = Describe(result);
        }
        catch (OperationCanceledException)
        {
            // Sayfa kapandı.
        }
        finally
        {
            IsScanning = false;
            RefreshRows();
        }
    }

    public void SetSelection(IReadOnlyList<ImportRowViewModel> rows)
    {
        _selected = rows;
        RefreshEditor();
    }

    /// <summary>Aktarma sırasını değiştirir.</summary>
    public void Move(int from, int to)
    {
        if (IsSelecting && from != to && from >= 0 && to >= 0 && from < Rows.Count && to < Rows.Count)
        {
            Rows.Move(from, to);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSelectFiles))]
    private async Task PickFilesAsync() =>
        await AddAsync(await _files.PickAudioAsync(_localization["Import_PickFiles"], ImportScanner.SupportedExtensions, ImportScanner.VideoExtensions));

    [RelayCommand(CanExecute = nameof(CanSelectFiles))]
    private async Task PickFolderAsync()
    {
        if (await _files.PickFolderAsync(_localization["Import_PickFolder"]) is { } folder)
        {
            await AddAsync([folder]);
        }
    }

    [RelayCommand]
    private void ToggleAllApproved()
    {
        var approve = !AreAllApproved;
        _isApprovingAll = true;
        foreach (var row in Rows)
        {
            row.IsApproved = approve;
        }

        _isApprovingAll = false;
        RefreshRows();
        RefreshEditor();
    }

    [RelayCommand]
    private void RemoveRow(ImportRowViewModel row) => Rows.Remove(row);

    [RelayCommand]
    private void ClearRows()
    {
        Rows.Clear();
        Message = null;
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        if (!await _notice.ConfirmAsync())
        {
            return;
        }

        var error = await _import.StartAsync([.. Rows.Where(row => row.IsApproved).Select(row => row.ToApproved())]);
        if (error is { } reason)
        {
            Message = _localization[$"ImportError_{reason}"];
            return;
        }

        // Onaylanmayanlar bu oturumdan çıkar; kaynak dosyaları yerinde kalır.
        ClearRows();
    }

    [RelayCommand]
    private void Stop() => _import.Stop();

    [RelayCommand]
    private void Resume() => _import.Resume();

    [RelayCommand]
    private async Task RollBackAsync()
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_RollBackTitle"],
            _localization.Format("Confirm_RollBackText", _import.Session?.Count(ImportItemStatus.Completed) ?? 0),
            _localization["Import_RollBack"])))
        {
            if (await _import.RollBackAsync())
            {
                _notifications.ShowInfo(_localization["Message_ImportRolledBack"]);
            }
            else
            {
                _notifications.ShowError(_localization["Error_SaveFailed"], isImportant: true);
            }
        }
    }

    [RelayCommand]
    private Task FinishAsync() => _import.FinishWithImportedAsync();

    [RelayCommand]
    private Task RetryFailedAsync() => _import.RetryFailedAsync();

    [RelayCommand]
    private Task NewImportAsync() => _import.CloseAsync();

    [RelayCommand]
    private async Task GoToLibraryAsync()
    {
        await _import.CloseAsync();
        _navigation.NavigateTo(AppPage.Library);
    }

    private void WarnAboutArtists()
    {
        foreach (var row in Rows)
        {
            row.Warning = row.Fields.PrimaryArtist.Length > 0
                && !row.Fields.ChosenArtists.ContainsKey(row.Fields.PrimaryArtist)
                && LibraryQueries.FindArtistsByName(_library.Current, row.Fields.PrimaryArtist).Count > 1
                    ? _localization["Import_AmbiguousArtist"]
                    : null;
        }
    }

    private string? Describe(ImportScanResult result)
    {
        var parts = new List<string>();
        if (result.Unsupported.Count > 0)
        {
            parts.Add(_localization.Format("Import_Unsupported", string.Join(", ", result.Unsupported.Select(Path.GetFileName))));
        }

        if (result.AlreadySelected.Count > 0)
        {
            parts.Add(_localization.Format("Import_AlreadySelected", string.Join(", ", result.AlreadySelected.Select(Path.GetFileName).Take(5))));
        }

        if (result.Unreadable.Count > 0)
        {
            parts.Add(_localization.Format("Import_Unreadable", string.Join(", ", result.Unreadable.Select(Path.GetFileName).Take(5))));
        }

        if (result.SilentVideos.Count > 0)
        {
            parts.Add(_localization.Format("Import_SilentVideo", string.Join(", ", result.SilentVideos.Select(Path.GetFileName).Take(5))));
        }

        if (result.SkippedVideos > 0)
        {
            parts.Add(_localization.Format("Import_SkippedVideos", result.SkippedVideos));
        }

        if (parts.Count == 0 && result.Candidates.Count == 0)
        {
            parts.Add(_localization["Import_NothingFound"]);
        }

        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    private void RefreshEditor()
    {
        var editable = _selected.Where(row => !row.IsApproved && Rows.Contains(row)).ToList();
        Editor = editable.Count == 0 ? null : new ImportEditorViewModel(editable, new(_library.Current, Rows, _localization), _localization, _files, () =>
        {
            WarnAboutArtists();
            RefreshEditor();
        });
    }

    private void RefreshRows()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(ApprovedText));
        OnPropertyChanged(nameof(ApproveAllText));
        StartCommand.NotifyCanExecuteChanged();
        if (Rows.Count == 0)
        {
            Editor = null;
        }
    }

    private void OnImportChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(string.Empty);
        PickFilesCommand.NotifyCanExecuteChanged();
        PickFolderCommand.NotifyCanExecuteChanged();
        StartCommand.NotifyCanExecuteChanged();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Message = null;
        foreach (var row in Rows)
        {
            row.RefreshTexts();
        }

        WarnAboutArtists();
        RefreshEditor();
        OnPropertyChanged(string.Empty);
    }
}
