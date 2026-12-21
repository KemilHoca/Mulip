using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Yazdıkça öneren seçici. Yandaki ok veya Aşağı tuşu bütün listeyi açar. Ok tuşları öneriler arasında gezer, Enter seçer, Esc öneriyi kapatır.</summary>
public sealed partial class ProfilePicker : UserControl
{
    private ProfilePickerViewModel? _viewModel;

    public ProfilePicker()
    {
        InitializeComponent();
        PickerText.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        PickerText.LostFocus += (_, _) => Close();
        PickerText.GotFocus += (_, _) => UpdatePopup();

        // Tıklama, kutunun odağı kaybetmesinden önce işlenir.
        SuggestionList.AddHandler(PointerPressedEvent, OnSuggestionPressed, RoutingStrategies.Tunnel);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _viewModel?.PropertyChanged -= OnViewModelChanged;
        _viewModel = DataContext as ProfilePickerViewModel;
        _viewModel?.PropertyChanged += OnViewModelChanged;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProfilePickerViewModel.Suggestions))
        {
            UpdatePopup();
        }
    }

    private void UpdatePopup() => SuggestionPopup.IsOpen = PickerText.IsFocused && _viewModel?.HasSuggestions == true;

    private void Close()
    {
        SuggestionPopup.IsOpen = false;
        _viewModel?.ShowsAll = false;
    }

    private void OnShowAll(object? sender, RoutedEventArgs e)
    {
        if (SuggestionPopup.IsOpen)
        {
            Close();
            return;
        }

        PickerText.Focus();
        _viewModel?.ShowsAll = true;
    }

    private void OnSuggestionPressed(object? sender, PointerPressedEventArgs e)
    {
        if ((e.Source as Control)?.DataContext is ProfileOption option)
        {
            _viewModel?.PickCommand.Execute(option);
            e.Handled = true;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is not { } viewModel)
        {
            return;
        }

        if (!SuggestionPopup.IsOpen)
        {
            if (e.Key == Key.Down && viewModel.HasOptions)
            {
                viewModel.ShowsAll = true;
                e.Handled = true;
            }

            return;
        }

        switch (e.Key)
        {
            case Key.Down:
                SuggestionList.SelectedIndex = Math.Min(SuggestionList.SelectedIndex + 1, SuggestionList.ItemCount - 1);
                break;
            case Key.Up:
                SuggestionList.SelectedIndex = Math.Max(SuggestionList.SelectedIndex - 1, 0);
                break;
            case Key.Enter when SuggestionList.SelectedItem is ProfileOption option:
                viewModel.PickCommand.Execute(option);
                break;
            case Key.Enter:
                viewModel.PickFirstCommand.Execute(null);
                break;
            case Key.Escape:
                Close();
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
