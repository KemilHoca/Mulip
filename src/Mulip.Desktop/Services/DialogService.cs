using CommunityToolkit.Mvvm.ComponentModel;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>Ana pencerenin üzerinde açılan form ve onay kutularını yönetir.</summary>
public sealed partial class DialogService : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    public partial DialogViewModel? Current { get; private set; }

    public bool IsOpen => Current is not null;

    /// <summary>Çalışma alanı kapanırken açık kutuyu vazgeçilmiş sayar.</summary>
    public void CloseCurrent() => Current?.Dismiss();

    /// <summary>Kutuyu açar ve kapanmasını bekler. Onaylandıysa <c>true</c> döner.</summary>
    public async Task<bool> ShowAsync(DialogViewModel dialog)
    {
        if (Current is not null)
        {
            return false;
        }

        Current = dialog;
        try
        {
            return await dialog.Completion;
        }
        finally
        {
            Current = null;
            (dialog as IDisposable)?.Dispose();
        }
    }
}
