using Avalonia.Controls;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Galerideki çift tıklama ve sürükleme hareketlerini ViewModel'e iletir.</summary>
public sealed partial class ArtistView : UserControl
{
    public ArtistView()
    {
        InitializeComponent();
        DragReorder.Attach(GalleryList, () => true, (dragged, target) =>
            dragged[0] is GalleryImage image && target is GalleryImage other && DataContext is ArtistViewModel viewModel
                ? viewModel.MoveImageAsync(image, other)
                : Task.CompletedTask,
            _ => this.FindResource("Str.Trash_KindImage") as string ?? "");
        GalleryList.DoubleTapped += (_, _) =>
        {
            if (GalleryList.SelectedItem is GalleryImage image)
            {
                (DataContext as ArtistViewModel)?.OpenImageCommand.Execute(image);
            }
        };
        GalleryList.ContextMenu!.Opening += (_, e) => e.Cancel = GalleryList.SelectedItem is null;
    }
}
