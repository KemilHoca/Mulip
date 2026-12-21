using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public enum RestoreChoice
{
    /// <summary>Hesap bu bilgisayarda var: aç ve birleştir.</summary>
    Merge,

    /// <summary>Hesap bu bilgisayarda yok: aynı hesabı yeniden kur.</summary>
    SameAccount,
    NewAccount,
}

/// <summary>
/// Karşılama ekranında yedekten geri yükleme: önce dosya ve parola, sonra ne yapılacağı. Şifresiz yedek
/// (<c>.mylibrary-open</c>) şifresiz hesap olarak kurulur; kurtarma anahtarı yoktur (Aşama 13).
/// </summary>
public sealed partial class RestoreViewModel : WelcomeStepViewModel, IDisposable
{
    private readonly WelcomeViewModel _welcome;
    private readonly AccountService _accounts;
    private readonly BackupService _backups;
    private CancellationTokenSource? _cancellation;
    private readonly BackupFlow _flow;
    private readonly LocalizationService _localization;
    private readonly IFilePicker _files;
    private string? _parentFolder;

    public RestoreViewModel(
        WelcomeViewModel welcome, AccountService accounts, BackupService backups, BackupFlow flow, LocalizationService localization, IFilePicker files)
    {
        (_welcome, _accounts, _backups, _flow, _localization, _files) = (welcome, accounts, backups, flow, localization, files);
        Credential = new CredentialViewModel(localization);
        Password = new NewPasswordViewModel(localization);
        BackupPassword = new NewPasswordViewModel(localization);
        PlainLock = new PlainLockViewModel(localization, isOptional: true);
        Source = new OpenBackupViewModel(backups, localization, files);
        Source.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OpenBackupViewModel.Backup))
            {
                OnOpened();
            }
        };
    }

    public OpenBackupViewModel Source { get; }

    public CredentialViewModel Credential { get; }

    public NewPasswordViewModel Password { get; }

    public NewPasswordViewModel BackupPassword { get; }

    /// <summary>Şifresiz hesap olarak kurulurken isteğe bağlı parola ve güvenlik sorusu.</summary>
    public PlainLockViewModel PlainLock { get; }

    /// <summary>Şifresiz hesabı birleştirmeden önce sorulan parola (hesabın parolası varsa).</summary>
    [ObservableProperty]
    public partial string? PlainPassword { get; set; } = "";

    [ObservableProperty]
    public partial string? PlainPasswordError { get; private set; }

    public bool IsPlainBackup => Source.Backup is { IsEncrypted: false };

    public bool IsEncryptedBackup => Source.Backup is { IsEncrypted: true };

    public bool IsPlainMerge => IsMerge && IsPlainBackup;

    public bool IsEncryptedMerge => IsMerge && IsEncryptedBackup;

    /// <summary>Şifresiz kurulumun ilerlemesi; müzik ve videolar da kopyalandığı için sürebilir.</summary>
    [ObservableProperty]
    public partial double Progress { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelRestoreCommand))]
    public partial bool IsRestoring { get; private set; }
    [ObservableProperty]
    public partial string? Name { get; set; } = "";

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    public string Location => _parentFolder ?? _localization["Create_DefaultLocation"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMerge), nameof(IsSameAccount), nameof(IsNewAccount), nameof(IsPlainMerge), nameof(IsEncryptedMerge))]
    public partial RestoreChoice Choice { get; set; }

    public bool IsMerge => Choice == RestoreChoice.Merge;

    public bool IsSameAccount => Choice == RestoreChoice.SameAccount;

    public bool IsNewAccount => Choice == RestoreChoice.NewAccount;

    /// <summary>Hesap bu bilgisayarda kayıtlı, klasörü yerinde ve yedekle aynı türde.</summary>
    public bool IsKnownAccount => Entry is { } entry && entry.IsEncrypted == Source.Backup!.IsEncrypted && AccountService.IsFolderAvailable(entry);

    public bool IsUnknownAccount => Source.IsOpened && !IsKnownAccount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand), nameof(BackCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    private AccountEntry? Entry => _accounts.Accounts.FirstOrDefault(entry => entry.Id == Source.Backup?.AccountId);

    private bool CanContinue => IsIdle && Source.IsOpened;

    /// <summary>Ayarlar'da açılmış yedekle, ayrı hesap seçili olarak başlar.</summary>
    public void Use(IBackupFile backup)
    {
        Source.Use(backup);
        Choice = RestoreChoice.NewAccount;
    }

    public void Dispose()
    {
        _cancellation?.Cancel();
        Source.Dispose();
    }

    private void OnOpened()
    {
        if (Source.Backup is { } backup)
        {
            Choice = IsKnownAccount ? RestoreChoice.Merge : RestoreChoice.SameAccount;
            Name = _localization.Format("Restore_CopyName", backup.AccountName);
        }

        OnPropertyChanged(nameof(IsKnownAccount));
        OnPropertyChanged(nameof(IsUnknownAccount));
        OnPropertyChanged(nameof(IsPlainBackup));
        OnPropertyChanged(nameof(IsEncryptedBackup));
        OnPropertyChanged(nameof(IsPlainMerge));
        OnPropertyChanged(nameof(IsEncryptedMerge));
        ContinueCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private async Task ChooseLocationAsync()
    {
        if (await _files.PickFolderAsync(_localization["Create_Location"]) is { } folder)
        {
            _parentFolder = folder;
            OnPropertyChanged(nameof(Location));
        }
    }

    [RelayCommand(CanExecute = nameof(CanContinue))]
    private Task ContinueAsync() => (IsMerge, IsPlainBackup) switch
    {
        (true, true) => MergePlainAsync(),
        (true, false) => MergeAsync(),
        (false, true) => RestorePlainAsync(),
        _ => PrepareAsync(),
    };

    /// <summary>Şifresiz hesabın parolası varsa önce o sorulur; yedeğin parolası yoktur.</summary>
    private async Task MergePlainAsync()
    {
        IsBusy = true;
        var opened = await _accounts.OpenPlainAsync(Entry!.Id, PlainPassword);
        IsBusy = false;
        if (opened.Value is not { } account)
        {
            PlainPasswordError = _localization[$"Account_{opened.Error}"];
            return;
        }

        (PlainPassword, PlainPasswordError) = ("", null);
        await _flow.MergeAsync(Source.Take(), account);
    }

    /// <summary>Şifresiz yedeği hesap olarak kurar ve açar.</summary>
    private async Task RestorePlainAsync()
    {
        NameError = IsNewAccount && string.IsNullOrWhiteSpace(Name) ? _localization["Account_NameRequired"] : null;
        var plainLock = PlainLock.Validate();
        if (plainLock is null || NameError is not null)
        {
            return;
        }

        var backup = (IOpenedPlainBackup)Source.Backup!;
        var name = IsNewAccount ? Name!.Trim() : backup.AccountName;
        (IsBusy, IsRestoring, Progress) = (true, true, 0);
        using var cancellation = _cancellation = new CancellationTokenSource();
        var progress = new Progress<double>(value => Progress = value);
        var restored = await _accounts.RestorePlainAsync(
            _parentFolder,
            folder => _backups.Plain.RestoreAsync(backup, new PlainRestore(IsNewAccount, name, plainLock), folder, progress, cancellation.Token));
        _cancellation = null;
        (IsBusy, IsRestoring) = (false, false);
        if (restored.Value is not { } account)
        {
            _welcome.Message = _localization[$"Account_{restored.Error}"];
            return;
        }

        PlainLock.Clear();
        Dispose();
        await _welcome.EnterAsync(account);
    }

    [RelayCommand(CanExecute = nameof(IsRestoring))]
    private void CancelRestore() => _cancellation?.Cancel();

    /// <summary>Birleştirmeden önce hesabın kendi sırrı istenir; eski bir yedek, değişen ana parolanın yerine geçmez.</summary>
    private async Task MergeAsync()
    {
        IsBusy = true;
        var opened = await _accounts.OpenAsync(Entry!.Id, Credential.ToCredential());
        IsBusy = false;
        if (opened.Value is not { } session)
        {
            Credential.ShowError(opened.Error);
            return;
        }

        Credential.Clear();
        await _flow.MergeAsync(Source.Take(), session);
    }

    private async Task PrepareAsync()
    {
        NameError = IsNewAccount && string.IsNullOrWhiteSpace(Name) ? _localization["Account_NameRequired"] : null;

        // Bütün alanlar birlikte sınanır; kullanıcı hataları tek seferde görür.
        var isValid = Password.Validate() & (!IsNewAccount || BackupPassword.Validate());
        if (!isValid || NameError is not null)
        {
            return;
        }

        IsBusy = true;
        var name = IsNewAccount ? Name!.Trim() : Source.Backup!.AccountName;
        var pending = await _backups.Encrypted.PrepareRestoreAsync(
            (IOpenedBackup)Source.Backup!, new RestoredAccount(IsNewAccount, name, Password.Password!, BackupPassword.Password ?? ""), _accounts.NewFolder(_parentFolder));
        IsBusy = false;
        _welcome.ShowRecoveryKey(pending, name, this, isRestore: true, created: () =>
        {
            Password.Clear();
            BackupPassword.Clear();
            Dispose();
        });
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Back()
    {
        PlainLock.Clear();
        Password.Clear();
        BackupPassword.Clear();
        Dispose();
        _welcome.ShowHome();
    }
}
