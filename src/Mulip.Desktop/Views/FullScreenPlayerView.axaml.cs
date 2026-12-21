using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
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

    private const double LyricsWidth = 460;
    private const double QueueWidth = 320;

    private PlayerViewModel? _viewModel;

    public FullScreenPlayerView()
    {
        InitializeComponent();
        StageArea.SizeChanged += (_, _) => PlaceStage();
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
    /// İki yana, açık panellerin genişi kadar eşit boşluk verir: içerik ortada kalır, geniş ekranda hiçbir şey kaymaz.
    /// Dar ekranda önce paneller sınırlarına kadar daralır, ancak ondan sonra kapak küçülür (özellik turu 2, 1. madde); kapak ve
    /// yazılar panellerin altında kalmaz.
    /// </summary>
    private void PlaceStage()
    {
        var (lyrics, queue) = (_viewModel?.IsFullScreenLyricsOpen == true, _viewModel?.IsFullScreenQueueOpen == true);

        // Kapağın bu yükseklikte alabileceği en büyük boy. Paneller, ona yer bıraktıktan sonra bir yana kalan kadar geniş olur.
        var artwork = Math.Clamp(StageArea.Bounds.Height - StageText.DesiredSize.Height - TextGap, MinStageWidth, MaxArtwork);
        var room = Math.Max(MinPanelWidth, ((StageArea.Bounds.Width - artwork) / 2) - Gap);
        var half = Math.Max(0, (StageArea.Bounds.Width - MinStageWidth) / 2);
        LyricsPanel.Width = Math.Min(LyricsWidth, room);
        QueuePanel.Width = Math.Min(QueueWidth, room);

        var widest = Math.Max(lyrics ? LyricsPanel.Width : 0, queue ? QueuePanel.Width : 0);
        Stage.Margin = new Thickness(widest == 0 ? 0 : Math.Min(widest + Gap, half), 0);
    }
}
