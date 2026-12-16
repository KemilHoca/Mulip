using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Yazılan değeri kutudan çıkınca uygular; Enter seçili satıra zaman basar.</summary>
public sealed partial class LyricsEditorView : UserControl
{
    public LyricsEditorView() => InitializeComponent();

    private LyricsEditorViewModel? ViewModel => DataContext as LyricsEditorViewModel;

    private void OnTextLostFocus(object? sender, RoutedEventArgs e) => ViewModel?.CommitPlainText();

    private void OnTimeLostFocus(object? sender, RoutedEventArgs e) => Commit(sender);

    private void OnLineLostFocus(object? sender, RoutedEventArgs e) => Commit(sender);

    /// <summary>Kutuya tıklamak satırı da seçer; düğmeler görünen satıra uygulanır.</summary>
    private void OnCellGotFocus(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } viewModel && (sender as Control)?.DataContext is LyricsEditorRow row)
        {
            viewModel.SelectedIndex = viewModel.Rows.IndexOf(row);
        }
    }

    private void OnCellKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Commit(sender);
            (sender as Visual)?.FindAncestorOfType<ListBoxItem>()?.Focus();
            e.Handled = true;
        }
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.Source is ListBoxItem && ViewModel?.StampCommand is { } stamp && stamp.CanExecute(null))
        {
            stamp.Execute(null);
            LineEditor.ScrollIntoView(LineEditor.SelectedIndex);
            LineEditor.ContainerFromIndex(LineEditor.SelectedIndex)?.Focus();
            e.Handled = true;
        }
    }

    private void Commit(object? sender)
    {
        if (ViewModel is not { } viewModel || sender is not TextBox { DataContext: LyricsEditorRow row } box)
        {
            return;
        }

        if (box.Classes.Contains("time"))
        {
            viewModel.CommitTime(row);
        }
        else
        {
            viewModel.CommitText(row);
        }
    }
}
