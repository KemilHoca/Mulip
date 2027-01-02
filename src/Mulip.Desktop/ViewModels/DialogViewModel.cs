using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mulip.Desktop.ViewModels;

public abstract partial class DialogViewModel(string title) : ObservableObject
{
    private readonly TaskCompletionSource<bool> _completion = new();

    public string Title { get; } = title;

    public Task<bool> Completion => _completion.Task;

    protected void Close(bool accepted) => _completion.TrySetResult(accepted);

    /// <summary>Onay istemeden vazgeçer; çalışma alanı kapanırken de kullanılır.</summary>
    public void Dismiss() => Close(accepted: false);

    /// <returns>Kaydedilmemiş iş varsa <c>false</c>; kutu açık kalır ve kullanıcıya sorar.</returns>
    protected virtual bool ConfirmCancel() => true;

    [RelayCommand]
    private void Cancel()
    {
        if (ConfirmCancel())
        {
            Dismiss();
        }
    }
}

/// <param name="isDanger">Silme gibi geri dönüşü zor bir iş; düğmesi kırmızıdır.</param>
/// <param name="canSilence">"Tekrar gösterme" kutusu görünsün mü?</param>
public sealed partial class ConfirmDialogViewModel(
    string title, string message, string confirmText, bool isDanger = true, bool canSilence = false) : DialogViewModel(title)
{
    public string Message { get; } = message;

    public string ConfirmText { get; } = confirmText;

    public bool IsDanger { get; } = isDanger;

    public bool CanSilence { get; } = canSilence;

    /// <summary>Bu soru bir daha gösterilmesin. Yalnız onaylanınca uygulanır; vazgeçilirse sayılmaz.</summary>
    [ObservableProperty]
    public partial bool IsSilenced { get; set; }

    [RelayCommand]
    private void Confirm() => Close(accepted: true);
}
