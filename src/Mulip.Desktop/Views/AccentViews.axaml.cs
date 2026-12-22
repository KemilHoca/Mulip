using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

public sealed partial class AccentEditorView : UserControl
{
    public AccentEditorView() => InitializeComponent();
}

/// <summary>Kaydedilen renkler: tıklamak rengi uygular, sağ tık menüsü veya Delete siler.</summary>
public sealed partial class SavedAccentsView : UserControl
{
    public SavedAccentsView() => InitializeComponent();

    /// <summary>Sağ tık yalnız menüyü açar; rengi seçip uygulamaz.</summary>
    private void OnSwatchPressed(object? sender, PointerPressedEventArgs e) =>
        e.Handled = e.GetCurrentPoint(this).Properties.IsRightButtonPressed;

    private void OnDeleteClick(object? sender, RoutedEventArgs e) => Delete((sender as Control)?.DataContext);

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && (e.Source as Control)?.DataContext is AccentSwatch swatch)
        {
            Delete(swatch);
            e.Handled = true;
        }
    }

    private void Delete(object? swatch) => (DataContext as AppearanceViewModel)?.DeleteAccentCommand.Execute(swatch as AccentSwatch);
}
