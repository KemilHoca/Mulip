using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Kurtarma anahtarını gösteren ve dosyaya kaydettiren ortak bölüm.</summary>
public sealed partial class RecoveryKeyDisplayViewModel(
    string recoveryKey, string accountName, LocalizationService localization, IFilePicker files) : ObservableObject
{
    public string RecoveryKey { get; } = recoveryKey;

    /// <summary>Okuması kolay olsun diye iki satır.</summary>
    public string DisplayText { get; } =
        $"{recoveryKey[..(recoveryKey.Length / 2)]}\n{recoveryKey[((recoveryKey.Length / 2) + 1)..]}";

    [ObservableProperty]
    public partial bool IsConfirmed { get; set; }

    [ObservableProperty]
    public partial string? SaveStatus { get; private set; }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var saved = await files.SaveTextAsync(
            localization["Recovery_Save"],
            localization["Recovery_FileName"],
            localization.Format("Recovery_FileText", accountName, RecoveryKey));
        SaveStatus = saved switch
        {
            true => localization["Recovery_Saved"],
            false => localization["Recovery_SaveFailed"],
            null => SaveStatus,
        };
    }
}

/// <summary>Yeni hesabın son adımı. Anahtar saklandı onayı verilmeden hesap diske yazılmaz.</summary>
public sealed partial class RecoveryKeyViewModel : WelcomeStepViewModel
{
    private readonly WelcomeViewModel _welcome;
    private readonly AccountService _accounts;
    private readonly IPendingAccount _pending;
    private readonly CreateAccountViewModel _previous;
    private readonly LocalizationService _localization;

    public RecoveryKeyViewModel(
        WelcomeViewModel welcome, AccountService accounts, IPendingAccount pending, string accountName,
        CreateAccountViewModel previous, LocalizationService localization, IFilePicker files)
    {
        _welcome = welcome;
        _accounts = accounts;
        _pending = pending;
        _previous = previous;
        _localization = localization;
        Key = new RecoveryKeyDisplayViewModel(pending.RecoveryKey, accountName, localization, files);
        Key.PropertyChanged += (_, _) => CreateCommand.NotifyCanExecuteChanged();
    }

    public RecoveryKeyDisplayViewModel Key { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand), nameof(BackCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    private bool CanCreate => IsIdle && Key.IsConfirmed;

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        IsBusy = true;
        _welcome.IsOpening = true;
        var created = await _accounts.CreateAsync(_pending);
        if (created.Value is { } session)
        {
            _pending.Dispose();
            _previous.Password.Clear();
            _previous.BackupPassword.Clear();
            await _welcome.EnterAsync(session);
            return;
        }

        _welcome.IsOpening = false;
        IsBusy = false;
        _welcome.Message = _localization[$"Account_{created.Error}"];
    }

    /// <summary>Geri dönülürse bu anahtar atılır; devam edilince yenisi üretilir.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Back()
    {
        _pending.Dispose();
        _welcome.Return(_previous);
    }
}
