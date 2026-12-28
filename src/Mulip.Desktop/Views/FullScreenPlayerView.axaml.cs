using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>
/// Tam ekran oynatıcı. Sözler sağdan, sıra soldan açılır; ikisi birlikte de açılabilir. Kapak ve yazılar ortada kalır
/// (karar: 18.12.2026).
/// </summary>
public sealed partial class FullScreenPlayerView : UserControl
{
    /// <summary>Panel ile kapak arasındaki boşluk.</summary>
    private const double Gap = 24;

    /// <summary>Dar pencerede kapak ve yazılara en az bu kadar yer kalır.</summary>
    private const double MinStageWidth = 280;

    /// <summary>Yer yetmezse panel bu genişliğe kadar daralır; daha dar pencerede kapağın kenarını örter.</summary>
    private const double MinPanelWidth = 260;

    /// <summary>Kapağın en büyük boyu (görünüşteki sınırla aynı) ve altındaki yazıyla arası.</summary>
    private const double MaxArtwork = 560;
    private const double TextGap = 20;

    /// <summary>Sözler ve sıra, kapağın bir yanında kalan yerin bu kadarını kaplar; çok geniş ekranda bir sınırda durur.</summary>
    private const double PanelShare = 0.85;
    private const double MaxPanelWidth = 600;

    /// <summary>Fare bu kadar durunca imleç gizlenir, oynayınca geri gelir (1.1.1, 17. madde).</summary>
    private static readonly TimeSpan IdleAfter = TimeSpan.FromSeconds(3);

    private readonly DispatcherTimer _idle;
    private Point? _pointer;
    private PlayerViewModel? _viewModel;

    public FullScreenPlayerView()
    {
        InitializeComponent();
        StageArea.SizeChanged += (_, _) => PlaceStage();
        _idle = new DispatcherTimer(IdleAfter, DispatcherPriority.Background, (_, _) =>
        {
            _idle!.Stop();
            Classes.Set("idle", _viewModel?.HidesPointer == true);
        });
        _idle.Stop();
        AddHandler(PointerPressedEvent, (_, _) => Wake(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnPointerSeen, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _pointer = null;
        Wake();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _idle.Stop();
    }

    /// <summary>Altındaki yazı değişince de "fare oynadı" bildirilir; yalnız yeri gerçekten değişen fare imleci gösterir.</summary>
    private void OnPointerSeen(object? sender, PointerEventArgs e)
    {
        var place = e.GetPosition(this);
        if (place != _pointer)
        {
            _pointer = place;
            Wake();
        }
    }

    private void Wake()
    {
        Classes.Set("idle", false);
        _idle.Stop();
        _idle.Start();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _viewModel?.PropertyChanged -= OnViewModelChanged;
        _viewModel = DataContext as PlayerViewModel;
        _viewModel?.PropertyChanged += OnViewModelChanged;
        PlaceStage();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerViewModel.IsFullScreenQueueOpen) or nameof(PlayerViewModel.IsFullScreenLyricsOpen))
        {
            PlaceStage();
        }
    }

    /// <summary>
    /// Sözler ve sıra hep aynı genişliktedir ve kapağa aynı uzaklıkta durur (22.12.2026, 11. madde); genişlikleri ekranla büyür.
    /// İki yana, panel kadar eşit boşluk verir: içerik ortada kalır, geniş ekranda hiçbir şey kaymaz.
    /// Dar ekranda önce paneller sınırlarına kadar daralır, ancak ondan sonra kapak küçülür (özellik turu 2, 1. madde); kapak ve
    /// yazılar panellerin altında kalmaz.
    /// </summary>
    private void PlaceStage()
    {
        var (lyrics, queue) = (_viewModel?.IsFullScreenLyricsOpen == true, _viewModel?.IsFullScreenQueueOpen == true);

        // Kapağın bu yükseklikte alabileceği en büyük boy. Paneller, ona yer bıraktıktan sonra bir yana kalan kadar geniş olur.
        var artwork = Math.Clamp(StageArea.Bounds.Height - StageText.DesiredSize.Height - TextGap, MinStageWidth, MaxArtwork);
        var side = (StageArea.Bounds.Width - artwork) / 2;
        var panel = Math.Clamp(Math.Min(side * PanelShare, side - Gap), MinPanelWidth, MaxPanelWidth);
        var half = Math.Max(0, (StageArea.Bounds.Width - MinStageWidth) / 2);
        LyricsPanel.Width = QueuePanel.Width = panel;
        Stage.Margin = new Thickness(lyrics || queue ? Math.Min(panel + Gap, half) : 0, 0);
    }
}
