using CommunityToolkit.Mvvm.ComponentModel;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed partial class NavigationItemViewModel(AppPage page, string titleKey) : ObservableObject
{
    public AppPage Page { get; } = page;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolTip))]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolTip))]
    public partial bool IsExpanded { get; set; }

    /// <summary>Menü daraltılınca metin görünmez; onun yerine ipucu gösterilir.</summary>
    public string? ToolTip => IsExpanded ? null : Title;

    public void RefreshTitle(LocalizationService localization) => Title = localization[titleKey];
}
