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

    /// <summary>Dekoratif hareketleri kapatır.</summary>
    public bool ReduceMotion { get; init; }

    public bool IsNavigationExpanded { get; init; } = true;

    public bool IsSidePanelOpen { get; init; } = true;

    public double SidePanelWidth
    {
        get;
        init => field = Math.Clamp(value, MinSidePanelWidth, MaxSidePanelWidth);
    } = 300;
}
