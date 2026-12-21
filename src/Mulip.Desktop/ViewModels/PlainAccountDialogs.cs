using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>
/// Şifresiz hesabın isteğe bağlı parolası ve güvenlik sorusu (Belge 01 §3.1, Aşama 13). Parola dosyaları korumaz; yalnız
/// uygulamada hesabı açarken sorulur. Parola konursa soru ve cevap da zorunludur.
/// </summary>
public sealed partial class PlainLockViewModel(LocalizationService localization, bool isOptional) : ObservableObject
{
    public NewPasswordViewModel Password { get; } = new(localization);

    /// <summary>Kurulumda parola isteğe bağlıdır; Ayarlar'daki "Parola koy" kutusunda zorunludur.</summary>
    public bool IsOptional { get; } = isOptional;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsFields))]
    public partial bool UsesPassword { get; set; } = !isOptional;

    public bool ShowsFields => UsesPassword || !IsOptional;

    [ObservableProperty]
    public partial string? Question { get; set; } = "";

    [ObservableProperty]
    public partial string? QuestionError { get; private set; }

    [ObservableProperty]
    public partial string? Answer { get; set; } = "";

    [ObservableProperty]
    public partial string? AnswerError { get; private set; }

    /// <returns>Alanlar geçerliyse kilit (parolasızsa <see cref="PlainLock.None"/>); değilse <c>null</c> ve hata alanları dolu.</returns>
    public PlainLock? Validate()
    {
        (QuestionError, AnswerError) = (null, null);
        if (!ShowsFields)
        {
            Password.Clear();
            return PlainLock.None;
        }

        var isValid = Password.Validate();
        var candidate = new PlainLock(Password.Password, Question, Answer);
        switch (candidate.Check())
        {
            case AccountError.QuestionRequired:
                QuestionError = localization["Account_QuestionRequired"];
                isValid = false;
                break;
            case AccountError.AnswerRequired:
                AnswerError = localization["Account_AnswerRequired"];
                isValid = false;
                break;
        }

        if (string.IsNullOrWhiteSpace(Answer) && QuestionError is null)
        {
            AnswerError = localization["Account_AnswerRequired"];
            isValid = false;
        }

        return isValid ? candidate : null;
    }

    public void Clear()
    {
        Password.Clear();
        Answer = "";
    }
}

/// <summary>Ayarlar: şifresiz hesaba parola koy veya parolayı ve güvenlik sorusunu değiştir.</summary>
public sealed partial class PlainPasswordViewModel : DialogViewModel
{
    private readonly IPlainAccount _account;
    private readonly LocalizationService _localization;

    public PlainPasswordViewModel(IPlainAccount account, LocalizationService localization)
        : base(localization[account.HasPassword ? "Plain_ChangePassword" : "Plain_SetPassword"])
    {
        (_account, _localization) = (account, localization);
        Lock = new PlainLockViewModel(localization, isOptional: false) { Question = account.SecurityQuestion ?? "" };
    }

    /// <summary>Parolası olan hesapta önce şimdiki parola sorulur.</summary>
    public bool AsksCurrent => _account.HasPassword;

    [ObservableProperty]
    public partial string? Current { get; set; } = "";

    [ObservableProperty]
    public partial string? CurrentError { get; private set; }

    public PlainLockViewModel Lock { get; }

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
        (CurrentError, GeneralError) = (null, null);
        if (Lock.Validate() is not { } plainLock)
        {
            return;
        }

        IsBusy = true;
        var error = await _account.SetPasswordAsync(AsksCurrent ? Current : null, plainLock);
        IsBusy = false;
        if (error == AccountError.None)
        {
            Current = "";
            Lock.Clear();
            Close(accepted: true);
        }
        else if (error == AccountError.WrongCredential)
        {
            CurrentError = _localization["Account_WrongCredential"];
        }
        else
        {
            GeneralError = _localization[$"Account_{error}"];
        }
    }
}

/// <summary>Ayarlar: şifresiz hesabın parolasını ve güvenlik sorusunu kaldır.</summary>
public sealed partial class RemovePlainPasswordViewModel(IPlainAccount account, LocalizationService localization)
    : DialogViewModel(localization["Plain_RemovePassword"])
{
    [ObservableProperty]
    public partial string? Current { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ApplyAsync()
    {
        IsBusy = true;
        var error = await account.RemovePasswordAsync(Current ?? "");
        IsBusy = false;
        Error = error == AccountError.None ? null : localization[$"Account_{error}"];
        if (error == AccountError.None)
        {
            Current = "";
            Close(accepted: true);
        }
    }
}
