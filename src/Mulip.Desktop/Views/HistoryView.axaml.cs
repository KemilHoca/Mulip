using Avalonia.Controls;
using Avalonia.Input;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Seçimi ve çift tıklamayı ViewModel'e iletir.</summary>
public sealed partial class HistoryView : UserControl
{
    public HistoryView()
    {
        InitializeComponent();
        HistoryList.ContainerPrepared += (_, e) => e.Container.Classes.Set("group", HistoryList.Items[e.Index] is HistoryDay);
    }

    private HistoryViewModel? ViewModel => DataContext as HistoryViewModel;

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        ViewModel?.Selected = [.. HistoryList.SelectedItems!.OfType<HistoryRow>()];

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Control)?.DataContext is HistoryRow row)
        {
            ViewModel?.PlayCommand.Execute(row);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Delete && e.Source is ListBoxItem && ViewModel?.HasSelection == true)
        {
            ViewModel.DeleteSelectedCommand.Execute(null);
            e.Handled = true;
        }
        else if (!e.Handled && e.Key == Key.Enter && (e.Source as ListBoxItem)?.DataContext is HistoryRow row)
        {
            ViewModel?.PlayCommand.Execute(row);
            e.Handled = true;
        }
    }
}
