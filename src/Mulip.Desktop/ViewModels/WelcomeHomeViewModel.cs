using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed partial class AccountRow(AccountEntry entry, string status, bool isAvailable, LocalizationService localization) : ObservableObject
{
    public AccountEntry Entry { get; } = entry;

    public string Name => Entry.Name;

    public string Status { get; } = status;

    public bool IsAvailable { get; } = isAvailable;

    /// <summary>Şifresiz hesap: listede klasör simgesi ve "Şifresiz" etiketi görünür (Aşama 13).</summary>
    public bool IsPlain => !Entry.IsEncrypted;

    /// <summary>Fotoğraf yoksa yuvarlağın içinde görünen baş harf.</summary>
    public string Initial { get; } = localization.Culture.TextInfo.ToUpper(StringInfo.GetNextTextElement(entry.Name.Trim()));

    /// <summary>Fotoğraf arkadan okunur. Şifreli hesabınki hesap açılmadan okunamaz; onda baş harf kalır (24.12.2026).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhoto))]
    public partial ArtworkSource? Photo { get; set; }

    public bool HasPhoto => Photo is not null;

    /// <summary>Parolası olan hesapta kilit simgesi görünür; parolasız hesapta kilitlenecek bir şey yoktur.</summary>
    [ObservableProperty]
    public partial bool IsLockable { get; set; }

    /// <summary>Hesap şu an parola sorulacak durumda; değilse simgenin halkası açıktır.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LockText))]
    public partial bool IsLocked { get; set; }

    public string LockText => localization[IsLocked ? "Welcome_Locked" : "Welcome_Lock"];
}

public sealed partial class WelcomeHomeViewModel : WelcomeStepViewModel
{
    private readonly WelcomeViewModel _welcome;
    private readonly AccountService _accounts;
    private readonly DialogService _dialogs;
    private readonly LocalizationService _localization;
    private readonly IFilePicker _files;

    public WelcomeHomeViewModel(
        WelcomeViewModel welcome, AccountService accounts, DialogService dialogs, LocalizationService localization, IFilePicker files)
    {
        _welcome = welcome;
        _accounts = accounts;
        _dialogs = dialogs;
        _localization = localization;
        _files = files;
        Refresh();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAccounts))]
    public partial IReadOnlyList<AccountRow> Accounts { get; private set; } = [];

    public bool HasAccounts => Accounts.Count > 0;

    public void Refresh()
    {
        Accounts = ReadAccounts();
        foreach (var row in Accounts)
        {
            _ = LoadPhotoAsync(row);
            _ = LoadLockAsync(row);
        }
    }

    private async Task LoadPhotoAsync(AccountRow row)
    {
        if (await _accounts.FindPhotoAsync(row.Entry) is { } photo)
        {
            row.Photo = new ArtworkSource(photo.Store, photo.Id);
        }
    }

    private async Task LoadLockAsync(AccountRow row)
    {
        if (!row.IsAvailable || (row.IsPlain && (await _accounts.ReadPlainAsync(row.Entry.Id)).Card is not { HasPassword: true }))
        {
            return;
        }

        row.IsLocked = !await _accounts.OpensWithoutPasswordAsync(row.Entry);
        row.IsLockable = true;
    }

    private IReadOnlyList<AccountRow> ReadAccounts() =>
    [
        .. _accounts.Accounts.Select(entry =>
        {
            var isAvailable = AccountService.IsFolderAvailable(entry);
            var status = !isAvailable ? _localization["Welcome_FolderMissing"]
                : entry.LastOpenedAt is { } opened
                    ? _localization.Format("Welcome_LastOpened", opened.ToLocalTime().ToString("g"))
                    : _localization["Welcome_NeverOpened"];
            return new AccountRow(entry, status, isAvailable, _localization);
        }),
    ];

    [RelayCommand]
    private Task OpenAsync(AccountRow row) => _welcome.OpenAccountAsync(row.Entry);

    /// <summary>
    /// Kilidi açık bırakılan veya hatırlanan hesabı, sorduktan sonra kilitler; bir sonraki açılışta parola sorulur (1.1.2).
    /// "Tekrar gösterme" seçilen hesapta sorulmaz. Kilitli hesapta yapılacak iş yoktur.
    /// </summary>
    [RelayCommand]
    private async Task LockAsync(AccountRow row)
    {
        if (row.IsLocked)
        {
            return;
        }

        if (_accounts.AsksBeforeLocking(row.Entry.Id))
        {
            var question = new ConfirmDialogViewModel(
                _localization["Confirm_LockTitle"], _localization.Format("Confirm_LockText", row.Name), _localization["Common_Ok"],
                isDanger: false, canSilence: true);
            if (!await _dialogs.ShowAsync(question))
            {
                return;
            }

            if (question.IsSilenced)
            {
                await _accounts.SetAsksBeforeLockingAsync(row.Entry.Id, asks: false);
            }
        }

        var isLocked = await _accounts.RequirePasswordAsync(row.Entry.Id);
        row.IsLocked = isLocked;
        _welcome.Message = isLocked ? null : _localization["Remember_NotForgotten"];
    }

    [RelayCommand]
    private void Create() => _welcome.ShowCreate();

    [RelayCommand]
    private void Restore() => _welcome.ShowRestore();

    [RelayCommand]
    private Task OpenDemoAsync() => _welcome.OpenDemoAsync();

    [RelayCommand]
    private async Task AddFolderAsync()
    {
        if (await _files.PickFolderAsync(_localization["Welcome_AddFolder"]) is not { } folder)
        {
            return;
        }

        var (error, id) = await _accounts.AddFolderAsync(folder);
        if (error == AccountError.None)
        {
            await _welcome.OpenAccountAsync(_accounts.Accounts.Single(entry => entry.Id == id));
        }
        else
        {
            _welcome.Message = _localization[$"Account_{error}"];
        }
    }

    [RelayCommand]
    private async Task LocateAsync(AccountRow row)
    {
        if (await _files.PickFolderAsync(_localization["Welcome_Locate"]) is not { } folder)
        {
            return;
        }

        var error = await _accounts.RelocateAsync(row.Entry.Id, folder);
        _welcome.Message = error == AccountError.None ? null : _localization[$"Account_{error}"];
        Refresh();
    }

    [RelayCommand]
    private async Task RemoveAsync(AccountRow row)
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_RemoveTitle"],
            _localization.Format("Confirm_RemoveText", row.Name, row.Entry.Folder),
            _localization["Confirm_RemoveAction"])))
        {
            var error = await _accounts.RemoveFromListAsync(row.Entry.Id);
            _welcome.Message = error == AccountError.None ? null : _localization[$"Account_{error}"];
            Refresh();
        }
    }
}
