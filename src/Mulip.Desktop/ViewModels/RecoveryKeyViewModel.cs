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
    private readonly WelcomeStepViewModel _previous;
    private readonly Action _created;
    private readonly LocalizationService _localization;

    public RecoveryKeyViewModel(
        WelcomeViewModel welcome, AccountService accounts, IPendingAccount pending, string accountName,
        WelcomeStepViewModel previous, bool isRestore, Action created, LocalizationService localization, IFilePicker files)
    {
        _welcome = welcome;
        _accounts = accounts;
        _pending = pending;
        _previous = previous;
        _created = created;
        IsRestore = isRestore;
        _localization = localization;
        Key = new RecoveryKeyDisplayViewModel(pending.RecoveryKey, accountName, localization, files);
        Key.PropertyChanged += (_, _) => CreateCommand.NotifyCanExecuteChanged();
    }

    public RecoveryKeyDisplayViewModel Key { get; }

    /// <summary>Yedekten kurulurken ilerleme ve iptal görünür.</summary>
    public bool IsRestore { get; }

    public bool IsRestoring => IsRestore && IsBusy;

    public string BusyText => _localization[IsRestore ? "Restore_Running" : "Create_Creating"];

    public string CreateText => _localization[IsRestore ? "Restore_Create" : "Recovery_Create"];

    [ObservableProperty]
    public partial double Progress { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand), nameof(BackCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(IsRestoring))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    private bool CanCreate => IsIdle && Key.IsConfirmed;

    [RelayCommand(CanExecute = nameof(CanCreate), IncludeCancelCommand = true)]
    private async Task CreateAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        _welcome.IsOpening = true;
        var created = await _accounts.CreateAsync(
            _pending, new Progress<double>(value => Progress = Math.Round(value, 2)), cancellationToken);
        if (created.Value is { } session)
        {
            _pending.Dispose();
            _created();
            await _welcome.EnterAsync(session);
            return;
        }

        _welcome.IsOpening = false;
        IsBusy = false;
        _welcome.Message = _localization[
            IsRestore && created.Error == AccountError.DataDamaged ? "Backup_ErrorDamaged" : $"Account_{created.Error}"];
    }

    /// <summary>Geri dönülürse bu anahtar atılır; devam edilince yenisi üretilir.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Back()
    {
        _pending.Dispose();
        _welcome.Return(_previous);
    }
}
