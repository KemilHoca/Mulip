using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mulip.Desktop.ViewModels;

public abstract partial class DialogViewModel(string title) : ObservableObject
{
    private readonly TaskCompletionSource<bool> _completion = new();

    public string Title { get; } = title;

    public Task<bool> Completion => _completion.Task;

    protected void Close(bool accepted) => _completion.TrySetResult(accepted);

    [RelayCommand]
    private void Cancel() => Close(accepted: false);
}

public sealed partial class ConfirmDialogViewModel(string title, string message, string confirmText) : DialogViewModel(title)
{
    public string Message { get; } = message;

    public string ConfirmText { get; } = confirmText;

    [RelayCommand]
    private void Confirm() => Close(accepted: true);
}
