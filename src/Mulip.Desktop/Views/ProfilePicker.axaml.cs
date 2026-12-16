using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Yazdıkça öneren seçici. Ok tuşları öneriler arasında gezer, Enter seçer, Esc öneriyi kapatır.</summary>
public sealed partial class ProfilePicker : UserControl
{
    private ProfilePickerViewModel? _viewModel;

    public ProfilePicker()
    {
        InitializeComponent();
        PickerText.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        PickerText.LostFocus += (_, _) => SuggestionPopup.IsOpen = false;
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
        if (!SuggestionPopup.IsOpen || _viewModel is not { } viewModel)
        {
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
                SuggestionPopup.IsOpen = false;
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
