using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Notifications;
using Mulip.Application.Preferences;

namespace Mulip.Desktop.Services;

/// <param name="CanUndo">Mesajın yanında "Geri al" düğmesi görünür.</param>
/// <param name="Undo">Kütüphane dışındaki işlemi geri alan eylem; boşsa kütüphanenin son işlemi geri alınır.</param>
public sealed record Notification(string Text, NoticeLevel Level, bool CanUndo = false, Func<Task>? Undo = null)
{
    public bool IsInfo => Level == NoticeLevel.Info;

    public bool IsWarning => Level == NoticeLevel.Warning;

    public bool IsError => Level == NoticeLevel.Error;
}

/// <summary>
/// İşlem sonucu mesajları. Bilgi ve uyarı kendiliğinden kaybolur, hata kullanıcı kapatana kadar kalır. Her mesaj, ekranda
/// gösterilmese de açık alanın bildirim geçmişine yazılır.
/// </summary>
public sealed partial class NotificationService(IInterfaceSounds sounds) : ObservableObject
{
    private static readonly TimeSpan InfoDuration = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan WarningDuration = TimeSpan.FromSeconds(12);

    private NotificationLog? _log;
    private PreferencesService? _preferences;

    [ObservableProperty]
    public partial Notification? Current { get; private set; }

    /// <summary>Açılan alanın geçmişi ve tercihleri; alan kapanınca bırakılır.</summary>
    public void Use(NotificationLog? log, PreferencesService? preferences) => (_log, _preferences) = (log, preferences);

    public void ShowInfo(string text) => Show(new Notification(text, NoticeLevel.Info));

    public void ShowWarning(string text) => Show(new Notification(text, NoticeLevel.Warning));

    /// <param name="isImportant">Veri kaybına yol açabilecek sorun; bildirim düzeyi kapalı olsa da gösterilir.</param>
    public void ShowError(string text, bool isImportant = false) => Show(new Notification(text, NoticeLevel.Error), isImportant);

    /// <summary>Geri alınabilen işlemin sonucu.</summary>
    public void ShowUndo(string text, Func<Task>? undo = null) =>
        Show(new Notification(text, NoticeLevel.Info, CanUndo: true, undo), isImportant: undo is not null);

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

    [RelayCommand]
    public void Dismiss() => Current = null;

    private void Show(Notification notification, bool isImportant = false)
    {
        _ = _log?.AddAsync(notification.Level, notification.Text);
        var preferences = _preferences?.Current;
        if (!isImportant && preferences is not null && !(notification.Level switch
        {
            NoticeLevel.Info => preferences.ShowsInfoNotices,
            NoticeLevel.Warning => preferences.ShowsWarningNotices,
            _ => preferences.ShowsErrorNotices,
        }))
        {
            return;
        }

        Current = notification;
        if (preferences?.UsesInterfaceSounds == true)
        {
            sounds.Play(notification.Level, preferences.InterfaceSoundVolume);
        }

        if (notification.Level == NoticeLevel.Error)
        {
            return;
        }

        DispatcherTimer.RunOnce(() =>
        {
            // Bu arada yeni bir mesaj geldiyse ona dokunulmaz.
            if (ReferenceEquals(Current, notification))
            {
                Dismiss();
            }
        }, notification.Level == NoticeLevel.Info ? InfoDuration : WarningDuration);
    }
}
