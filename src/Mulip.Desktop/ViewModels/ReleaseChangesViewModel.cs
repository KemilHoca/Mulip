using CommunityToolkit.Mvvm.ComponentModel;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Hakkında sayfasından açılan, sürüm seçilerek okunan ayrıntılı değişiklik listesi.</summary>
public sealed partial class ReleaseChangesViewModel : DialogViewModel
{
    public ReleaseChangesViewModel(LocalizationService localization)
        : base(localization["About_Notes"])
    {
        Versions = ReleaseChanges.Read(localization.Language);
        Selected = Versions[0];
    }

    public IReadOnlyList<VersionChanges> Versions { get; }

    [ObservableProperty]
    public partial VersionChanges Selected { get; set; }
}
