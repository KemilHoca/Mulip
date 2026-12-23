using CommunityToolkit.Mvvm.ComponentModel;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Hakkında sayfasından açılan üçüncü taraf lisansları.</summary>
public sealed partial class LicensesViewModel : DialogViewModel
{
    public LicensesViewModel(LocalizationService localization)
        : base(localization["Help_Licenses"])
    {
        Components = LicenseTexts.Read();
        Selected = Components[0];
    }

    public IReadOnlyList<LicenseText> Components { get; }

    [ObservableProperty]
    public partial LicenseText Selected { get; set; }
}
