using CommunityToolkit.Mvvm.ComponentModel;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed partial class NavigationItemViewModel(AppPage page, string titleKey) : ObservableObject
{
    public AppPage Page { get; } = page;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolTip), nameof(AccessibleTitle))]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolTip))]
    public partial bool IsExpanded { get; set; }

    /// <summary>Dikkat isteyen konu sayısı; sıfırsa görünmez.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBadge), nameof(AccessibleTitle))]
    public partial int Badge { get; set; }

    public bool HasBadge => Badge > 0;

    /// <summary>Ekran okuyucu sayacı da okur.</summary>
    public string AccessibleTitle => HasBadge ? $"{Title}, {Badge}" : Title;

    /// <summary>Menü daraltılınca metin görünmez; onun yerine ipucu gösterilir.</summary>
    public string? ToolTip => IsExpanded ? null : Title;

    public void RefreshTitle(LocalizationService localization) => Title = localization[titleKey];
}
