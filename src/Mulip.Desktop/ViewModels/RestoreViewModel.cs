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

/// <summary>Karşılama ekranında yedekten geri yükleme: önce dosya ve parola, sonra ne yapılacağı.</summary>
public sealed partial class RestoreViewModel : WelcomeStepViewModel, IDisposable
{
    private readonly WelcomeViewModel _welcome;
    private readonly AccountService _accounts;
    private readonly IAccountBackups _backups;
    private readonly BackupFlow _flow;
    private readonly LocalizationService _localization;
    private readonly IFilePicker _files;
    private string? _parentFolder;

    public RestoreViewModel(
        WelcomeViewModel welcome, AccountService accounts, IAccountBackups backups, BackupFlow flow, LocalizationService localization, IFilePicker files)
    {
        (_welcome, _accounts, _backups, _flow, _localization, _files) = (welcome, accounts, backups, flow, localization, files);
        Credential = new CredentialViewModel(localization);
        Password = new NewPasswordViewModel(localization);
        BackupPassword = new NewPasswordViewModel(localization);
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

    [ObservableProperty]
    public partial string? Name { get; set; } = "";

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    public string Location => _parentFolder ?? _localization["Create_DefaultLocation"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMerge), nameof(IsSameAccount), nameof(IsNewAccount))]
    public partial RestoreChoice Choice { get; set; }

    public bool IsMerge => Choice == RestoreChoice.Merge;

    public bool IsSameAccount => Choice == RestoreChoice.SameAccount;

    public bool IsNewAccount => Choice == RestoreChoice.NewAccount;

    /// <summary>Hesap bu bilgisayarda kayıtlı ve klasörü yerinde.</summary>
    public bool IsKnownAccount => Entry is { } entry && AccountService.IsFolderAvailable(entry);

    public bool IsUnknownAccount => Source.IsOpened && !IsKnownAccount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand), nameof(BackCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    private AccountEntry? Entry => _accounts.Accounts.FirstOrDefault(entry => entry.Id == Source.Backup?.AccountId);

    private bool CanContinue => IsIdle && Source.IsOpened;

    /// <summary>Ayarlar'da açılmış yedekle, ayrı hesap seçili olarak başlar.</summary>
    public void Use(IOpenedBackup backup)
    {
        Source.Use(backup);
        Choice = RestoreChoice.NewAccount;
    }

    public void Dispose() => Source.Dispose();

    private void OnOpened()
    {
        if (Source.Backup is { } backup)
        {
            Choice = IsKnownAccount ? RestoreChoice.Merge : RestoreChoice.SameAccount;
            Name = _localization.Format("Restore_CopyName", backup.AccountName);
        }

        OnPropertyChanged(nameof(IsKnownAccount));
        OnPropertyChanged(nameof(IsUnknownAccount));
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
    private Task ContinueAsync() => IsMerge ? MergeAsync() : PrepareAsync();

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
        var pending = await _backups.PrepareRestoreAsync(
            Source.Backup!, new RestoredAccount(IsNewAccount, name, Password.Password!, BackupPassword.Password ?? ""), _accounts.NewFolder(_parentFolder));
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
        Password.Clear();
        BackupPassword.Clear();
        Dispose();
        _welcome.ShowHome();
    }
}
