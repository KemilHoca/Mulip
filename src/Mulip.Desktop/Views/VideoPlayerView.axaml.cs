using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Uygulama içi ve tam ekran video. Tam ekranda fare durunca denetimler gizlenir.</summary>
public sealed partial class VideoPlayerView : UserControl
{
    private static readonly TimeSpan IdleAfter = TimeSpan.FromSeconds(3);

    private readonly DispatcherTimer _idle;

    public VideoPlayerView()
    {
        InitializeComponent();
        _idle = new DispatcherTimer(IdleAfter, DispatcherPriority.Background, (_, _) => Hide());
        _idle.Stop();
        Surface.DoubleTapped += (_, _) => ViewModel?.ToggleFullScreenCommand.Execute(null);
        Surface.Tapped += (_, _) => ViewModel?.TogglePlayCommand.Execute(null);
        AddHandler(KeyDownEvent, (_, _) => Wake(), RoutingStrategies.Tunnel);
    }

    private VideoPlayerViewModel? ViewModel => DataContext as VideoPlayerViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Wake();
        Dispatcher.UIThread.Post(() => Focus(), DispatcherPriority.Loaded);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _idle.Stop();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Wake();
    }

    private void Wake()
    {
        Classes.Set("idle", false);
        _idle.Stop();
        _idle.Start();
    }

    private void Hide()
    {
        _idle.Stop();
        Classes.Set("idle", ViewModel is { IsFullScreen: true, IsPlaying: true });
    }
}
