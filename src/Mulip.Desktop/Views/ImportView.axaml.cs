using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Sürükle-bırak, seçim ve sıralama hareketlerini ViewModel'e iletir; iş mantığı içermez.</summary>
public sealed partial class ImportView : UserControl
{
    private ImportRowViewModel? _dragged;

    public ImportView()
    {
        InitializeComponent();
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);

        // Liste ok tuşlarını kendisi kullanır; sıralama kısayolu ondan önce yakalanır.
        ImportList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
    }

    private ImportViewModel? ViewModel => DataContext as ImportViewModel;

    private void OnDragOver(object? sender, DragEventArgs e) =>
        e.DragEffects = ViewModel?.CanSelectFiles == true && e.DataTransfer.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var paths = (e.DataTransfer.TryGetFiles() ?? []).Select(item => item.TryGetLocalPath()).OfType<string>().ToList();
        _ = ViewModel?.AddAsync(paths);
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        ViewModel?.SetSelection([.. ImportList.SelectedItems!.OfType<ImportRowViewModel>()]);

    private void OnHandlePressed(object? sender, PointerPressedEventArgs e)
    {
        _dragged = (sender as Control)?.DataContext as ImportRowViewModel;
        e.Pointer.Capture(sender as IInputElement);
        e.Handled = true;
    }

    private void OnHandleMoved(object? sender, PointerEventArgs e)
    {
        if (_dragged is null || ViewModel is not { } viewModel)
        {
            return;
        }

        var target = ImportList.GetVisualDescendants().OfType<ListBoxItem>().FirstOrDefault(item =>
            e.GetPosition(item) is { Y: >= 0 } position && position.Y < item.Bounds.Height);
        if (target?.DataContext is ImportRowViewModel row && row != _dragged)
        {
            viewModel.Move(viewModel.Rows.IndexOf(_dragged), viewModel.Rows.IndexOf(row));
        }
    }

    private void OnHandleReleased(object? sender, PointerReleasedEventArgs e)
    {
        _dragged = null;
        e.Pointer.Capture(null);
    }

    /// <summary>Fare kullanmadan sıralama: Alt + Yukarı/Aşağı.</summary>
    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.Alt && e.Key is (Key.Up or Key.Down) && ViewModel is { } viewModel)
        {
            var index = ImportList.SelectedIndex;
            var target = Math.Clamp(index + (e.Key == Key.Up ? -1 : 1), 0, viewModel.Rows.Count - 1);
            viewModel.Move(index, target);
            ImportList.SelectedIndex = target;
            e.Handled = true;
        }
    }
}
