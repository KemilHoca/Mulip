using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>
/// Tam ekran oynatıcı. Sözler sağdan, sıra soldan açılır; kapak ve yazılar ortada kalır (karar: 18.12.2026).
/// </summary>
public sealed partial class FullScreenPlayerView : UserControl
{
    /// <summary>Panel ile kapak arasındaki boşluk.</summary>
    private const double Gap = 24;

    /// <summary>Dar pencerede kapak ve yazılara en az bu kadar yer kalır.</summary>
    private const double MinStageWidth = 280;

    /// <summary>Yer yetmezse panel bu genişliğe kadar daralır; daha dar pencerede kapağın kenarını örter.</summary>
    private const double MinPanelWidth = 260;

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
    /// İki yana panel genişliği kadar eşit boşluk verir: içerik ortada kalır, geniş ekranda hiçbir şey kaymaz. Dar
    /// ekranda önce kapak küçülür, sonra panel daralır; kapak ve yazılar panelin altında kalmaz.
    /// </summary>
    private void PlaceStage()
    {
        var preferred = _viewModel switch
        {
            { IsFullScreenLyricsOpen: true } => LyricsWidth,
            { IsFullScreenQueueOpen: true } => QueueWidth,
            _ => 0,
        };

        // Kapağa en az MinStageWidth bıraktıktan sonra bir yana düşen yer.
        var half = Math.Max(0, (StageArea.Bounds.Width - MinStageWidth) / 2);
        var panel = Math.Clamp(half - Gap, MinPanelWidth, Math.Max(MinPanelWidth, preferred));
        LyricsPanel.Width = _viewModel?.IsFullScreenLyricsOpen == true ? panel : LyricsWidth;
        QueuePanel.Width = _viewModel?.IsFullScreenQueueOpen == true ? Math.Min(panel, QueueWidth) : QueueWidth;
        Stage.Margin = new Thickness(preferred == 0 ? 0 : Math.Min(panel + Gap, half), 0);
    }
}
