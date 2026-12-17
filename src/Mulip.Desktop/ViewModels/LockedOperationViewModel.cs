using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>
/// Hesap kilitliyken süren işin ekranı. Bu sırada kütüphane ve oynatıcı kapalıdır; hesaba yalnız bu iş yazar.
/// </summary>
public abstract partial class LockedOperationViewModel(LocalizationService localization) : ObservableObject
{
    private readonly CancellationTokenSource _cancellation = new();

    protected LocalizationService Localization { get; } = localization;

    protected CancellationToken Cancellation => _cancellation.Token;

    /// <summary>Arka planda süren bölüm; uygulama kapanırken artıklarını silmesi beklenir.</summary>
    public Task Work { get; private set; } = Task.CompletedTask;

    [ObservableProperty]
    public partial string Title { get; protected set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    public partial double Progress { get; protected set; }

    public string ProgressText => Progress.ToString("P0", Localization.Culture);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    public partial bool IsCancelling { get; private set; }

    private bool CanCancel => !IsCancelling;

    /// <summary>İş bitince döner; hesap bundan sonra yeniden açılır.</summary>
    public abstract Task RunAsync(IAccountSession account);

    [RelayCommand(CanExecute = nameof(CanCancel))]
    public void Cancel()
    {
        IsCancelling = true;
        _cancellation.Cancel();
    }

    protected Task<T> Track<T>(Task<T> work)
    {
        Work = work;
        return work;
    }

    /// <summary>Ekrana saniyede en çok 100 adım bildirir.</summary>
    protected IProgress<double> ReportProgress()
    {
        var last = -1;
        return new Progress<double>(value =>
        {
            if ((int)(value * 100) is var step && step != last)
            {
                last = step;
                Progress = value;
            }
        });
    }
}
