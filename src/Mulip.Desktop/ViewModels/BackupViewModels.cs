using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Export;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Yedeklemeden önceki kutu: boyut, yedekleme parolası (yalnız şifreli hesapta) ve dosyanın yeri.</summary>
public sealed partial class BackupDialogViewModel : DialogViewModel
{
    private readonly IAccount _account;
    private readonly BackupService _backups;
    private readonly LocalizationService _localization;
    private readonly IFilePicker _files;

    public BackupDialogViewModel(IAccount account, BackupService backups, LocalizationService localization, IFilePicker files)
        : base(localization["Backup_Title"])
    {
        (_account, _backups, _localization, _files) = (account, backups, localization, files);
        SizeText = localization["Backup_Measuring"];
        _ = MeasureAsync();
    }

    /// <summary>Seçilen dosya; kutu onaylanınca doludur.</summary>
    public string? Path { get; private set; }

    [ObservableProperty]
    public partial string SizeText { get; private set; }

    [ObservableProperty]
    public partial string? Password { get; set; } = "";

    /// <summary>Şifresiz hesabın yedeği parolasızdır; parola kutusu yerine uyarı görünür.</summary>
    public bool IsEncrypted => _account.IsEncrypted;

    public bool IsPlain => !IsEncrypted;

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    private async Task MeasureAsync()
    {
        var space = await _backups.EstimateAsync(_account, targetPath: null);
        SizeText = _localization.Format("Backup_Size", AudioText.Size(space.Needed));
    }

    /// <summary>Parola önce sınanır: açılamayacak bir yedek alınmaz.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ContinueAsync()
    {
        (IsBusy, Error) = (true, null);
        try
        {
            if (_account is IAccountSession session
                && await session.VerifyAsync(new Credential(CredentialKind.BackupPassword, Password ?? "")) != AccountError.None)
            {
                Error = _localization["Account_WrongCredential"];
                return;
            }

            var extension = BackupService.ExtensionOf(_account);
            if (await _files.PickTargetAsync(_localization["Backup_Title"], ExportNames.Clean(_account.Profile.Name), extension) is not { } path)
            {
                return;
            }

            var space = await _backups.EstimateAsync(_account, path);
            if (!space.IsEnough)
            {
                Error = _localization.Format(
                    "Backup_NoSpace", AudioText.Size(space.Needed), AudioText.Size(space.Available!.Value));
                return;
            }

            Path = path;
            Close(accepted: true);
        }
        finally
        {
            IsBusy = false;
        }
    }
}

/// <summary>Yedeği yazar ve doğrular.</summary>
public sealed class BackupRunViewModel(BackupService backups, string path, string password, LocalizationService localization)
    : LockedOperationViewModel(localization)
{
    public BackupResult Result { get; private set; } = new(BackupError.Cancelled);

    public string Hint => Localization["Backup_RunningHint"];

    public override async Task RunAsync(IAccount account)
    {
        Title = Localization["Backup_Running"];
        Result = await Track(backups.CreateAsync(account, path, password, ReportProgress(), Cancellation));
    }
}

/// <summary>
/// Yedek dosyasını ve (şifreli yedekte) parolasını sorar, dosyayı baştan sona denetler. Karşılama ekranı ve Ayarlar ortak
/// kullanır. İki uzantı da seçilebilir: <c>.mylibrary</c> ve <c>.mylibrary-open</c>.
/// </summary>
public sealed partial class OpenBackupViewModel(BackupService backups, LocalizationService localization, IFilePicker files) : ObservableObject, IDisposable
{
    private CancellationTokenSource? _cancellation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileName), nameof(HasFile), nameof(NeedsPassword), nameof(IsPlainFile))]
    [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
    public partial string? Path { get; private set; }

    public string? FileName => System.IO.Path.GetFileName(Path);

    public bool HasFile => Path is not null;

    /// <summary>Şifresiz yedeğin parolası yoktur.</summary>
    public bool IsPlainFile => Path is { } path && BackupService.IsPlainFile(path);

    public bool NeedsPassword => HasFile && !IsPlainFile;

    [ObservableProperty]
    public partial string? Password { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    public partial double Progress { get; private set; }

    public string ProgressText => Progress.ToString("P0", localization.Culture);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenCommand), nameof(ChooseCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    private bool CanOpen => IsIdle && HasFile;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpened), nameof(Description))]
    public partial IBackupFile? Backup { get; private set; }

    public bool IsOpened => Backup is not null;

    public string? Description => Backup is { } backup
        ? localization.Format("Backup_Opened", backup.AccountName, backup.CreatedAt.ToLocalTime().ToString("g"), AudioText.Size(backup.Size))
        : null;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ChooseAsync()
    {
        if (await files.PickBackupAsync(localization["Backup_Choose"]) is { } path)
        {
            Close();
            (Path, Error) = (path, null);
        }
    }

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private async Task OpenAsync()
    {
        Close();
        (IsBusy, Error, Progress) = (true, null, 0);
        using var cancellation = _cancellation = new CancellationTokenSource();
        var opened = await backups.OpenAsync(
            Path!, Password ?? "", new Progress<double>(value => Progress = Math.Round(value, 2)), cancellation.Token);
        _cancellation = null;
        IsBusy = false;
        if (opened.Value is { } backup)
        {
            if (cancellation.IsCancellationRequested)
            {
                backup.Dispose();
                return;
            }

            Password = "";
            Backup = backup;
        }
        else if (opened.Error != BackupError.Cancelled)
        {
            Error = localization[$"Backup_Error{opened.Error}"];
        }
    }

    /// <summary>Başka bir ekranda açılmış yedeği devralır.</summary>
    public void Use(IBackupFile backup)
    {
        Close();
        Backup = backup;
    }

    /// <summary>Yedeğin sahipliğini bırakır; kapatmak artık çağırana aittir.</summary>
    public IBackupFile Take()
    {
        var backup = Backup!;
        Backup = null;
        return backup;
    }

    public void Dispose()
    {
        _cancellation?.Cancel();
        Close();
    }

    private void Close()
    {
        Backup?.Dispose();
        Backup = null;
    }
}

/// <summary>Açık hesaptayken yedekten geri yükleme kutusu.</summary>
public sealed partial class RestoreDialogViewModel : DialogViewModel, IDisposable
{
    private readonly Guid _accountId;
    private readonly bool _isEncrypted;

    public RestoreDialogViewModel(IAccount account, BackupService backups, LocalizationService localization, IFilePicker files)
        : base(localization["Restore_Title"])
    {
        (_accountId, _isEncrypted) = (account.Id, account.IsEncrypted);
        Source = new OpenBackupViewModel(backups, localization, files);
        Source.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OpenBackupViewModel.Backup))
            {
                // Yedek çağırana geçerken boşalır; kullanıcının seçimi o sırada değişmez.
                IsMerge = Source.IsOpened ? IsSameAccount : IsMerge;
                OnPropertyChanged(nameof(IsSameAccount));
                OnPropertyChanged(nameof(IsOtherAccount));
                OnPropertyChanged(nameof(IsOtherKind));
                ContinueCommand.NotifyCanExecuteChanged();
            }
        };
    }

    public OpenBackupViewModel Source { get; }

    /// <summary>Birleştirilebilir: aynı hesabın ve aynı türün yedeği.</summary>
    public bool IsSameAccount => Source.Backup is { } backup && backup.AccountId == _accountId && backup.IsEncrypted == _isEncrypted;

    public bool IsOtherAccount => Source.IsOpened && !IsSameAccount && !IsOtherKind;

    /// <summary>Şifreli hesaba şifresiz yedek (veya tersi): birleştirilemez, yalnız ayrı hesap kurulur.</summary>
    public bool IsOtherKind => Source.Backup is { } backup && backup.IsEncrypted != _isEncrypted;

    /// <summary>Açık hesapla birleştir; değilse karşılama ekranında ayrı hesap kurulur.</summary>
    [ObservableProperty]
    public partial bool IsMerge { get; set; }

    /// <summary>Vazgeçilirse yedek kapanır; onaylanırsa çağıran devralır.</summary>
    public void Dispose()
    {
        if (!Completion.Result)
        {
            Source.Dispose();
        }
    }

    [RelayCommand(CanExecute = nameof(CanContinue))]
    private void Continue() => Close(accepted: true);

    private bool CanContinue() => Source.IsOpened;
}
