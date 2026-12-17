using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Pencerede ne görüneceğine karar verir: açık çalışma alanı, kilitli iş veya karşılama ekranı.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly WorkspaceHost _host;
    private readonly WelcomeViewModel _welcome;

    public MainViewModel(WorkspaceHost host, WelcomeViewModel welcome, DialogService dialogs)
    {
        _host = host;
        _welcome = welcome;
        Dialogs = dialogs;
        _host.Changed += (_, _) =>
        {
            if (_host.Shell is null && _host.Operation is null)
            {
                _welcome.ShowStart();
            }

            OnPropertyChanged(nameof(Screen));
        };
        _host.StorageLost += (_, _) => _welcome.ReportStorageLost();
    }

    public DialogService Dialogs { get; }

    public ObservableObject Screen => _host.Operation ?? (ObservableObject?)_host.Shell ?? _welcome;

    /// <summary>Hesap listesini okur; uygulama normal kapatılmışsa son hesabı açar.</summary>
    [RelayCommand]
    private Task StartAsync() => _welcome.StartAsync();
}
