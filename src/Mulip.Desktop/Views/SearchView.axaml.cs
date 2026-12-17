using Avalonia.Controls;
using Avalonia.Input;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

public sealed partial class SearchView : UserControl
{
    public SearchView() => InitializeComponent();

    /// <summary>Enter aramayı hatırlar, Esc kutuyu boşaltır.</summary>
    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape) || DataContext is not SearchViewModel viewModel)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            viewModel.RememberCommand.Execute(null);
        }
        else
        {
            viewModel.ClearTextCommand.Execute(null);
        }

        e.Handled = true;
    }
}
