using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Application.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed record DeviceRow(Guid Id, string Name, string Status, bool CanRevoke);

/// <summary>Ayarlar sayfasının hesap bölümü. Demo'da hesap yoktur ve bölüm görünmez.</summary>
public sealed partial class AccountSettingsViewModel : ObservableObject, IDisposable
{
    private readonly IAccount? _account;
    private readonly AccountService _accounts;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly LocalizationService _localization;
    private readonly IFilePicker _files;
    private readonly ArtworkService _artwork;
    private readonly BackupFlow _backup;
    private readonly AccountFlow _flow;

    public AccountSettingsViewModel(
        WorkspaceHost host, AccountService accounts, DialogService dialogs,
        NotificationService notifications, LocalizationService localization, IFilePicker files, ArtworkService artwork,
        BackupFlow backup, AccountFlow flow)
    {
        _flow = flow;
        _backup = backup;
        _artwork = artwork;
        _account = host.Account;
        _accounts = accounts;
        _dialogs = dialogs;
        _notifications = notifications;
        _localization = localization;
        _files = files;
        Name = _account?.Profile.Name;
        Description = _account?.Profile.Description;
        _localization.LanguageChanged += OnLanguageChanged;
        RefreshDevices();
        _ = RefreshRememberedAsync();
    }

    /// <summary>Hesabın adı değişti; menüdeki ad da yenilenmelidir.</summary>
    public event EventHandler? ProfileChanged;

    public bool IsAvailable => _account is not null;

    /// <summary>Şifreli hesap: parolalar, kurtarma anahtarı, cihazlar ve anahtar yenileme görünür.</summary>
    public bool IsEncrypted => _account is IAccountSession;

    /// <summary>Şifresiz hesap (Aşama 13): isteğe bağlı parola ve güvenlik sorusu.</summary>
    public bool IsPlain => _account is IPlainAccount;

    public bool HasPlainPassword => _account is IPlainAccount { HasPassword: true };

    public bool HasNoPlainPassword => _account is IPlainAccount { HasPassword: false };

    public string? SecurityQuestionText => (_account as IPlainAccount)?.SecurityQuestion is { } question
        ? _localization.Format("Plain_QuestionIs", question)
        : null;

    public string? AccountName => _account?.Profile.Name;

    public string? Folder => _account?.Folder;

    public ArtworkSource? Photo => ArtworkSource.From(_artwork.Store, _account?.Profile.PhotoId);

    public bool HasPhoto => Photo is not null;

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    [ObservableProperty]
    public partial string? Description { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDevices))]
    public partial IReadOnlyList<DeviceRow> Devices { get; private set; } = [];

    public bool HasDevices => Devices.Count > 0;

    /// <summary>"Beni hatırla" açık mı? Açıksa Güvenlik bölümünde kapatma düğmesi görünür (1.1.2).</summary>
    [ObservableProperty]
    public partial bool IsPasswordRemembered { get; private set; }

    /// <summary>Hesap listesindeki kilit simgesi bu hesabı kilitlemeden önce sorsun mu? (1.1.2)</summary>
    public bool AsksBeforeLocking
    {
        get => _account is { } account && _accounts.AsksBeforeLocking(account.Id);
        set
        {
            if (_account is { } account && value != AsksBeforeLocking)
            {
                _ = _accounts.SetAsksBeforeLockingAsync(account.Id, value);
            }
        }
    }

    public void Dispose() => _localization.LanguageChanged -= OnLanguageChanged;

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        var error = await _account!.UpdateProfileAsync(Name ?? "", Description ?? "");
        NameError = error == AccountError.NameRequired ? _localization["Account_NameRequired"] : null;
        if (error == AccountError.None)
        {
            await _accounts.RememberAsync(_account);
            ProfileChanged?.Invoke(this, EventArgs.Empty);
            _notifications.ShowInfo(_localization["Settings_ProfileSaved"]);
        }
        else if (NameError is null)
        {
            _notifications.ShowError(_localization[$"Account_{error}"], isImportant: error == AccountError.StorageFailed);
        }
    }

    /// <summary>Seçilen görselin küçültülmüş kopyası hesaba şifreli yazılır; kaynak dosya değişmez.</summary>
    [RelayCommand]
    private async Task ChangePhotoAsync()
    {
        if (await _files.PickImageAsync(_localization["Settings_ChoosePhoto"]) is not { } path)
        {
            return;
        }

        if (await _artwork.ImportAsync(path) is not { } id)
        {
            _notifications.ShowError(_localization["Error_InvalidImage"]);
            return;
        }

        if (!await SetPhotoAsync(id))
        {
            _artwork.Store.Delete(id);
        }
    }

    [RelayCommand]
    private Task RemovePhotoAsync() => SetPhotoAsync(null);

    private async Task<bool> SetPhotoAsync(Guid? id)
    {
        var error = await _account!.SetPhotoAsync(id);
        if (error != AccountError.None)
        {
            _notifications.ShowError(_localization[$"Account_{error}"], isImportant: error == AccountError.StorageFailed);
            return false;
        }

        OnPropertyChanged(nameof(Photo));
        OnPropertyChanged(nameof(HasPhoto));
        ProfileChanged?.Invoke(this, EventArgs.Empty);
        _notifications.ShowInfo(_localization["Settings_ProfileSaved"]);
        return true;
    }

    [RelayCommand]
    private Task BackUpAsync() => _backup.BackUpAsync();

    [RelayCommand]
    private Task RestoreBackupAsync() => _backup.RestoreAsync();

    [RelayCommand]
    private Task MoveFolderAsync() => _flow.MoveAsync();

    [RelayCommand]
    private Task RenewMasterKeyAsync() => _flow.RenewKeyAsync();

    [RelayCommand]
    private Task DeleteAccountAsync() => _flow.DeleteAsync();

    [RelayCommand]
    private async Task SetPlainPasswordAsync()
    {
        if (_account is not IPlainAccount plain)
        {
            return;
        }

        var hadPassword = plain.HasPassword;
        if (await _dialogs.ShowAsync(new PlainPasswordViewModel(plain, _localization)))
        {
            OnPlainLockChanged();
            _notifications.ShowInfo(_localization[hadPassword ? "Message_PasswordChanged" : "Plain_PasswordSet"]);
        }
    }

    [RelayCommand]
    private async Task RemovePlainPasswordAsync()
    {
        if (_account is IPlainAccount plain && await _dialogs.ShowAsync(new RemovePlainPasswordViewModel(plain, _localization)))
        {
            OnPlainLockChanged();
            _notifications.ShowInfo(_localization["Plain_PasswordRemoved"]);
        }
    }

    [RelayCommand]
    private async Task ForgetPasswordAsync()
    {
        if (await _accounts.SetPasswordRememberedAsync(_account!, remembers: false))
        {
            _notifications.ShowInfo(_localization["Remember_Stopped"]);
        }
        else
        {
            _notifications.ShowError(_localization["Remember_NotForgotten"]);
        }

        await RefreshRememberedAsync();
    }

    private async Task RefreshRememberedAsync() => IsPasswordRemembered =
        _account is { } account && _accounts.Accounts.FirstOrDefault(entry => entry.Id == account.Id) is { } entry
        && (!IsPlain || HasPlainPassword) && await _accounts.OpensWithoutPasswordAsync(entry);

    [RelayCommand]
    private Task ChangePasswordAsync() => ChangeAsync(CredentialKind.Password, "Message_PasswordChanged");

    [RelayCommand]
    private Task ChangeBackupPasswordAsync() => ChangeAsync(CredentialKind.BackupPassword, "Message_BackupPasswordChanged");

    [RelayCommand]
    private async Task RenewRecoveryKeyAsync()
    {
        if (_account is IAccountSession session && await _dialogs.ShowAsync(new RenewRecoveryKeyViewModel(session, _localization, _files)))
        {
            _notifications.ShowInfo(_localization["Message_RecoveryKeyRenewed"]);
        }
    }

    [RelayCommand]
    private async Task RevokeAsync(DeviceRow device)
    {
        if (!await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_RevokeTitle"],
            _localization.Format("Confirm_RevokeText", device.Name),
            _localization["Device_Revoke"])))
        {
            return;
        }

        var error = await ((IAccountSession)_account!).RevokeDeviceAsync(device.Id);
        if (error == AccountError.None)
        {
            RefreshDevices();
            await RefreshRememberedAsync();
            _notifications.ShowInfo(_localization["Message_DeviceRevoked"]);
        }
        else
        {
            _notifications.ShowError(_localization[$"Account_{error}"], isImportant: error == AccountError.StorageFailed);
        }
    }

    private async Task ChangeAsync(CredentialKind slot, string successKey)
    {
        if (_account is IAccountSession session && await _dialogs.ShowAsync(new ChangePasswordViewModel(slot, session, _localization)))
        {
            await RefreshRememberedAsync();
            _notifications.ShowInfo(_localization[successKey]);
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => RefreshDevices();

    private void OnPlainLockChanged()
    {
        OnPropertyChanged(nameof(HasPlainPassword));
        OnPropertyChanged(nameof(HasNoPlainPassword));
        OnPropertyChanged(nameof(SecurityQuestionText));
        _ = RefreshRememberedAsync();
        ProfileChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshDevices() => Devices =
    [
        .. ((_account as IAccountSession)?.Devices ?? []).OrderBy(device => device.RevokedAt is not null).ThenByDescending(device => device.AddedAt)
            .Select(device => new DeviceRow(
                device.Id,
                device.Id == ((IAccountSession)_account!).CurrentDeviceId ? _localization.Format("Device_Current", device.Name) : device.Name,
                device.RevokedAt is { } revoked
                    ? _localization.Format("Device_RevokedAt", revoked.ToLocalTime().ToString("g"))
                    : _localization.Format("Device_AddedAt", device.AddedAt.ToLocalTime().ToString("g")),
                device.RevokedAt is null)),
    ];
}
