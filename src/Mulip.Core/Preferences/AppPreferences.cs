using Mulip.Core.Library;
using Mulip.Core.Playback;

namespace Mulip.Core.Preferences;

public enum ThemeMode
{
    Dark,
    Light,
    System,
}

public enum UiLanguage
{
    Turkish,
    English,
}

/// <summary>Çalışma alanına ait görünüm tercihleri. Değişmezdir; güncelleme için <c>with</c> kullanılır.</summary>
public sealed record AppPreferences
{
    public const double MinSidePanelWidth = 240;
    public const double MaxSidePanelWidth = 420;

    public static AppPreferences Default { get; } = new();

    public ThemeMode Theme { get; init; } = ThemeMode.Dark;

    /// <summary>Boşsa kullanıcı henüz seçim yapmamıştır ve işletim sisteminin dili kullanılır.</summary>
    public UiLanguage? Language { get; init; }

    public AudioSettings Audio { get; init; } = AudioSettings.Default;

    /// <summary>Tam ekran oynatıcının arka planı kapağın renklerinden oluşur.</summary>
    public bool UsesArtworkBackground { get; init; } = true;

    /// <summary>Pencerenin kapatma düğmesi uygulamadan çıkmak yerine sistem tepsisine küçültür.</summary>
    public bool ClosesToTray { get; init; }

    /// <summary>Dekoratif hareketleri kapatır.</summary>
    public bool ReduceMotion { get; init; }

    public LibraryViewSettings LibraryView { get; init; } = LibraryViewSettings.Default;

    /// <summary>Çöp Kutusu'nun saklama süresi (gün); 0 sınırsız.</summary>
    public int TrashRetentionDays
    {
        get;
        init => field = TrashRules.RetentionChoices.Contains(value) ? value : TrashRules.DefaultRetentionDays;
    } = TrashRules.DefaultRetentionDays;

    public bool IsNavigationExpanded { get; init; } = true;

    public bool IsSidePanelOpen { get; init; } = true;

    public double SidePanelWidth
    {
        get;
        init => field = Math.Clamp(value, MinSidePanelWidth, MaxSidePanelWidth);
    } = 300;
}
