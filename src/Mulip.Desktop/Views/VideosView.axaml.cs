using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Çift tıklama ve Enter videoyu açar.</summary>
public sealed partial class VideosView : UserControl
{
    public VideosView() => InitializeComponent();

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is null)
        {
            Play();
        }
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.Source is ListBoxItem)
        {
            Play();
            e.Handled = true;
        }
    }

    private void Play()
    {
        if (VideoList.SelectedItem is VideoRow row)
        {
            (DataContext as VideosViewModel)?.PlayCommand.Execute(row);
        }
    }
}
