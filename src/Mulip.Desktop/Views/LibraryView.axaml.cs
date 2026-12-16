using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Çift tıklama ve Enter hareketlerini "çal" komutuna iletir.</summary>
public sealed partial class LibraryView : UserControl
{
    public LibraryView()
    {
        InitializeComponent();
        SongList.AddHandler(KeyDownEvent, OnSongKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnSongDoubleTapped(object? sender, TappedEventArgs e) => Play((e.Source as Control)?.DataContext as SongRow);

    private void OnSongKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SongList.SelectedItem is SongRow row)
        {
            Play(row);
            e.Handled = true;
        }
    }

    private void Play(SongRow? row)
    {
        if (row is not null)
        {
            (DataContext as LibraryViewModel)?.PlayRowCommand.Execute(row);
        }
    }
}
