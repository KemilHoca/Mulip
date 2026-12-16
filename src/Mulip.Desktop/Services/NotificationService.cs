using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mulip.Desktop.Services;

public sealed record Notification(string Text, bool IsError);

/// <summary>İşlem sonucu mesajları. Bilgi kendiliğinden kaybolur, hata kullanıcı kapatana kadar kalır.</summary>
public sealed partial class NotificationService : ObservableObject
{
    private static readonly TimeSpan InfoDuration = TimeSpan.FromSeconds(6);

    [ObservableProperty]
    public partial Notification? Current { get; private set; }

    public void ShowInfo(string text)
    {
        var notification = new Notification(text, IsError: false);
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
