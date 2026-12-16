using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Ana parolayı veya yedekleme parolasını değiştirme kutusu.</summary>
public sealed partial class ChangePasswordViewModel(
    CredentialKind slot, IAccountSession account, LocalizationService localization)
    : DialogViewModel(localization[slot == CredentialKind.Password ? "Settings_ChangePassword" : "Settings_ChangeBackupPassword"])
{
    public CredentialViewModel Proof { get; } = CreateProof(slot, localization);

    public NewPasswordViewModel NewPassword { get; } = new(localization);

    [ObservableProperty]
    public partial string? GeneralError { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ApplyAsync()
    {
        GeneralError = null;
        if (!NewPassword.Validate())
        {
            return;
        }

        IsBusy = true;
        var error = await account.ChangePasswordAsync(slot, Proof.ToCredential(), NewPassword.Password!);
        IsBusy = false;

        if (error == AccountError.None)
        {
            Proof.Clear();
            NewPassword.Clear();
            Close(accepted: true);
        }
        else if (error is AccountError.WrongCredential or AccountError.RecoveryKeyMistyped)
        {
            Proof.ShowError(error);
        }
        else
        {
            GeneralError = localization[$"Account_{error}"];
        }
    }

    /// <summary>Her parola için önce kendi eski değeri sorulur; diğer iki sır da kabul edilir.</summary>
    private static CredentialViewModel CreateProof(CredentialKind slot, LocalizationService localization)
    {
        var proof = new CredentialViewModel(localization);
        proof.UseCommand.Execute(slot);
        return proof;
    }
}

/// <summary>Kurtarma anahtarını iki adımda yeniler: kimlik doğrula, yeni anahtarı sakla ve etkinleştir.</summary>
public sealed partial class RenewRecoveryKeyViewModel(
    IAccountSession account, LocalizationService localization, IFilePicker files)
    : DialogViewModel(localization["Settings_RenewRecoveryKey"])
{
    private IPendingRecoveryKey? _pending;

    public CredentialViewModel Proof { get; } = new(localization);

    /// <summary>Kimlik doğrulanana kadar boştur.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsProofStep))]
    public partial RecoveryKeyDisplayViewModel? Key { get; private set; }

    public bool IsProofStep => Key is null;

    [ObservableProperty]
    public partial string? GeneralError { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowKeyCommand), nameof(ActivateCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    private bool CanActivate => IsIdle && Key is { IsConfirmed: true };

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ShowKeyAsync()
    {
        IsBusy = true;
        var prepared = await account.PrepareRecoveryKeyAsync(Proof.ToCredential());
        IsBusy = false;
        if (prepared.Value is not { } pending)
        {
            Proof.ShowError(prepared.Error);
            return;
        }

        _pending = pending;
        Proof.Clear();
        var key = new RecoveryKeyDisplayViewModel(pending.RecoveryKey, account.Profile.Name, localization, files);
        key.PropertyChanged += (_, _) => ActivateCommand.NotifyCanExecuteChanged();
        Key = key;
    }

    [RelayCommand(CanExecute = nameof(CanActivate))]
    private async Task ActivateAsync()
    {
        IsBusy = true;
        var error = await account.ActivateRecoveryKeyAsync(_pending!);
        IsBusy = false;
        if (error == AccountError.None)
        {
            Close(accepted: true);
        }
        else
        {
            GeneralError = localization[$"Account_{error}"];
        }
    }
}
