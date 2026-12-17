using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mulip.Desktop.Services;

/// <param name="CanUndo">Mesajın yanında "Geri al" düğmesi görünür.</param>
/// <param name="Undo">Kütüphane dışındaki işlemi geri alan eylem; boşsa kütüphanenin son işlemi geri alınır.</param>
public sealed record Notification(string Text, bool IsError, bool CanUndo = false, Func<Task>? Undo = null);

/// <summary>İşlem sonucu mesajları. Bilgi kendiliğinden kaybolur, hata kullanıcı kapatana kadar kalır.</summary>
public sealed partial class NotificationService : ObservableObject
{
    private static readonly TimeSpan InfoDuration = TimeSpan.FromSeconds(6);

    [ObservableProperty]
    public partial Notification? Current { get; private set; }

    public void ShowInfo(string text) => Show(new Notification(text, IsError: false));

    /// <summary>Geri alınabilen işlemin sonucu.</summary>
    public void ShowUndo(string text, Func<Task>? undo = null) => Show(new Notification(text, IsError: false, CanUndo: true, undo));

    /// <summary>"Geri al" düğmesine basıldı.</summary>
    public event EventHandler? UndoRequested;

    [RelayCommand]
    private async Task UndoAsync()
    {
        if (Current?.Undo is { } undo)
        {
            Dismiss();
            await undo();
        }
        else
        {
            UndoRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Show(Notification notification)
    {
        Current = notification;
        DispatcherTimer.RunOnce(() =>
        {
            // Bu arada yeni bir mesaj geldiyse ona dokunulmaz.
            if (ReferenceEquals(Current, notification))
            {
                Dismiss();
            }
        }, InfoDuration);
    }

    public void ShowError(string text) => Current = new Notification(text, IsError: true);

    [RelayCommand]
    public void Dismiss() => Current = null;
}
