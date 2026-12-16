using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Mulip.Core.Preferences;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Yalnız açık sekmenin görünümünü oluşturur; gizli sekmeler zaman izlemez.</summary>
public sealed class SidePanelTemplate : IDataTemplate
{
    public bool Match(object? data) => data is SidePanelTabItem;

    public Control? Build(object? data) => data is SidePanelTabItem { Kind: var kind, Content: var content }
        ? kind switch
        {
            SidePanelTab.Queue => new QueueView { DataContext = content },
            SidePanelTab.Lyrics => new LyricsView { DataContext = content },
            SidePanelTab.Artist => new PlayingArtistView { DataContext = content },
            _ => new NowPlayingView { DataContext = content },
        }
        : null;
}
