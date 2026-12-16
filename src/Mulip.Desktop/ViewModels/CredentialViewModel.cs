using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Üç sırdan biriyle kimlik doğrulama alanı: ana parola, yedekleme parolası veya kurtarma anahtarı.</summary>
public sealed partial class CredentialViewModel(LocalizationService localization) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Label), nameof(IsPassword), nameof(IsBackupPassword), nameof(IsRecoveryKey), nameof(PasswordChar))]
    public partial CredentialKind Kind { get; private set; }

    [ObservableProperty]
    public partial string? Secret { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public string Label => localization[$"Unlock_{Kind}"];

    public bool IsPassword => Kind == CredentialKind.Password;

    public bool IsBackupPassword => Kind == CredentialKind.BackupPassword;

    public bool IsRecoveryKey => Kind == CredentialKind.RecoveryKey;

    /// <summary>Kurtarma anahtarı uzun olduğu ve kontrol edilerek yazıldığı için gizlenmez.</summary>
    public char PasswordChar => IsRecoveryKey ? '\0' : '●';

    public Credential ToCredential() => new(Kind, Secret ?? "");

    public void ShowError(AccountError error)
    {
        Error = error == AccountError.None ? null : localization[$"Account_{error}"];
        if (error == AccountError.WrongCredential && !IsRecoveryKey)
        {
            Secret = "";
        }
    }

    public void Clear() => Secret = "";

    [RelayCommand]
    private void Use(CredentialKind kind)
    {
        Kind = kind;
        Secret = "";
        Error = null;
    }
}
