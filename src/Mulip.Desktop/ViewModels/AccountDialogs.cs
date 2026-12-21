using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Hesabı silme kutusu: önce yedek al veya yedeksiz sil.</summary>
public sealed partial class DeleteAccountViewModel(IAccount account, LocalizationService localization)
    : DialogViewModel(localization["Settings_DeleteAccount"])
{
    /// <summary>Parolasız şifresiz hesapta yalnız hesabın adı yazdırılır.</summary>
    public bool AsksPassword { get; } = account is not IPlainAccount { HasPassword: false };

    public string Intro { get; } = localization.Format("Account_DeleteIntro", account.Profile.Name, account.Folder);

    public string NameLabel { get; } = localization.Format("Account_DeleteTypeName", account.Profile.Name);

    /// <summary>Başka cihazda devam et; değilse bir daha kullanılmayacak.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsForever))]
    public partial bool KeepsBackup { get; set; } = true;

    public bool IsForever => !KeepsBackup;

    [ObservableProperty]
    public partial string? Password { get; set; } = "";

    [ObservableProperty]
    public partial string? PasswordError { get; private set; }

    [ObservableProperty]
    public partial string? TypedName { get; set; } = "";

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ContinueAsync()
    {
        if (KeepsBackup)
        {
            Close(accepted: true);
            return;
        }

        NameError = TypedName?.Trim() == account.Profile.Name.Trim() ? null : localization["Account_DeleteNameMismatch"];
        IsBusy = true;
        var error = account switch
        {
            IAccountSession session => await session.VerifyAsync(new Credential(CredentialKind.Password, Password ?? "")),
            IPlainAccount plain => await plain.VerifyAsync(Password),
            _ => AccountError.WrongCredential,
        };
        IsBusy = false;
        PasswordError = error == AccountError.None ? null : localization[$"Account_{error}"];
        if (NameError is null && PasswordError is null)
        {
            Password = "";
            Close(accepted: true);
        }
    }
}

/// <summary>Ana şifreleme anahtarını yenileme kutusu: iki parola, sonra yeni kurtarma anahtarı.</summary>
public sealed partial class RenewMasterKeyViewModel(
    IAccountSession account, AccountService accounts, LocalizationService localization, IFilePicker files)
    : DialogViewModel(localization["Settings_RenewMasterKey"]), IDisposable
{
    /// <summary>Onaylanan kutudan sonra çağıran kapatır.</summary>
    public IPendingAccount? Pending { get; private set; }

    [ObservableProperty]
    public partial string? Password { get; set; } = "";

    [ObservableProperty]
    public partial string? PasswordError { get; private set; }

    [ObservableProperty]
    public partial string? BackupPassword { get; set; } = "";

    [ObservableProperty]
    public partial string? BackupPasswordError { get; private set; }

    [ObservableProperty]
    public partial string? GeneralError { get; private set; }

    /// <summary>Parolalar doğrulanana kadar boştur.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPasswordStep))]
    public partial RecoveryKeyDisplayViewModel? Key { get; private set; }

    public bool IsPasswordStep => Key is null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand), nameof(StartCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    private bool CanStart => IsIdle && Key is { IsConfirmed: true };

    public void Dispose()
    {
        if (!Completion.IsCompletedSuccessfully || !Completion.Result)
        {
            Pending?.Dispose();
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ContinueAsync()
    {
        (IsBusy, GeneralError) = (true, null);
        try
        {
            // Hangi parolanın yanlış olduğu kendi alanında görünsün diye ikisi de ayrı sınanır.
            PasswordError = await CheckAsync(CredentialKind.Password, Password);
            BackupPasswordError = await CheckAsync(CredentialKind.BackupPassword, BackupPassword);
            if (PasswordError is not null || BackupPasswordError is not null)
            {
                return;
            }

            var prepared = await accounts.PrepareRenewalAsync(account, Password ?? "", BackupPassword ?? "");
            if (prepared.Value is not { } pending)
            {
                GeneralError = localization[$"Account_{prepared.Error}"];
                return;
            }

            if (Completion.IsCompleted)
            {
                // Bu sırada vazgeçildi veya hesap kilitlendi.
                pending.Dispose();
                return;
            }

            (Pending, Password, BackupPassword) = (pending, "", "");
            var key = new RecoveryKeyDisplayViewModel(pending.RecoveryKey, account.Profile.Name, localization, files);
            key.PropertyChanged += (_, _) => StartCommand.NotifyCanExecuteChanged();
            Key = key;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start() => Close(accepted: true);

    private async Task<string?> CheckAsync(CredentialKind kind, string? secret) =>
        await account.VerifyAsync(new Credential(kind, secret ?? "")) is var error and not AccountError.None ? localization[$"Account_{error}"] : null;
}
