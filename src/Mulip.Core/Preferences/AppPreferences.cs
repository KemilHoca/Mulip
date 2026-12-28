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

/// <summary>Sağ panelin sekmeleri, varsayılan sırasıyla.</summary>
public enum SidePanelTab
{
    NowPlaying,
    Queue,
    Lyrics,
    Artist,
}

/// <summary>Çalışma alanına ait görünüm tercihleri. Değişmezdir; güncelleme için <c>with</c> kullanılır.</summary>
public sealed record AppPreferences
{
    public const double MinSidePanelWidth = 240;
    public const double MaxSidePanelWidth = 420;

    public static AppPreferences Default { get; } = new();

    /// <summary>
    /// Her ayarın son değişme zamanı (ör. <c>Audio.Preset</c>); yedek birleştirilirken hangisinin yeni olduğu bununla
    /// anlaşılır. Aşama 11'den önce değişen ayarın zamanı bilinmez ve burada yoktur.
    /// </summary>
    public IReadOnlyDictionary<string, DateTimeOffset>? ChangedAt { get; init; }

    public ThemeMode Theme { get; init; } = ThemeMode.Dark;

    /// <summary>Vurgu rengi, <c>#RRGGBB</c>. Tanınmayan metin varsayılana döner.</summary>
    public string Accent { get; init => field = AccentColors.Normalize(value) ?? AccentColors.Default; } = AccentColors.Default;

    /// <summary>Kullanıcının kaydettiği özel renkler, kaydedilme sırasıyla. Bilgisayardaki ortak liste açılış ekranının tercihlerindedir.</summary>
    public IReadOnlyList<string> SavedAccents { get; init => field = AccentColors.NormalizeSaved(value); } = [];

    public InterfaceScale Scale { get; init; } = InterfaceScale.Normal;

    public InterfaceDensity Density { get; init; } = InterfaceDensity.Standard;

    public TextSize TextSize { get; init; } = TextSize.Normal;

    public HighContrastMode HighContrast { get; init; } = HighContrastMode.System;

    /// <summary>
    /// Renk teması: zeminler vurgu rengine hafifçe çalar, pencere köşesinden yumuşak bir renk geçişi gelir. Kapalıyken
    /// koyu tema simsiyahtır (karar: 18.12.2026).
    /// </summary>
    public bool TintsSurfaces { get; init; } = true;

    /// <summary>Kapatılan düzey ekrana gelmez, bildirim geçmişine yine yazılır.</summary>
    public bool ShowsInfoNotices { get; init; } = true;

    public bool ShowsWarningNotices { get; init; } = true;

    public bool ShowsErrorNotices { get; init; } = true;

    /// <summary>Bildirim gelince kısa bir ses duyulur.</summary>
    public bool UsesInterfaceSounds { get; init; }

    /// <summary>Arayüz seslerinin müzikten bağımsız düzeyi (0–100).</summary>
    public int InterfaceSoundVolume { get; init => field = Math.Clamp(value, 0, 100); } = 50;

    /// <summary>Yeni bir özellik ilk kullanıldığında yardım balonları gösterilir.</summary>
    public bool ShowsHints { get; init; } = true;

    /// <summary>Bitirilen veya atlanan yardım balonları.</summary>
    public IReadOnlyList<string> SeenHints { get; init => field = value ?? []; } = [];

    /// <summary>Boşsa kullanıcı henüz seçim yapmamıştır ve işletim sisteminin dili kullanılır.</summary>
    public UiLanguage? Language { get; init; }

    public AudioSettings Audio { get; init; } = AudioSettings.Default;

    /// <summary>Tam ekran oynatıcının arka planı kapağın renklerinden oluşur.</summary>
    public bool UsesArtworkBackground { get; init; } = true;

    /// <summary>Tam ekran oynatıcı bütün ekranı kaplar; kapalıyken yalnız Mulip penceresini kaplar (karar: 28.12.2026).</summary>
    public bool UsesWholeScreen { get; init; } = true;

    /// <summary>Tam ekran oynatıcıda duran farenin imleci gizlenir (varsayılan açık, karar: 28.12.2026).</summary>
    public bool HidesPointer { get; init; } = true;

    /// <summary>Pencerenin kapatma düğmesi uygulamadan çıkmak yerine sistem tepsisine küçültür (varsayılan açık, karar: 22.12.2026).</summary>
    public bool ClosesToTray { get; init; } = true;

    /// <summary>Dekoratif hareketleri kapatır.</summary>
    public bool ReduceMotion { get; init; }

    /// <summary>Tam ekranda şarkının Canvas'ı oynatılır.</summary>
    public bool UsesCanvas { get; init; } = true;

    /// <summary>Canvas önde, kapak arkada; değilse kapak önde, Canvas bulanık arkada.</summary>
    public bool IsCanvasInFront { get; init; } = true;

    /// <summary>Videonun müzikten bağımsız ses düzeyi (0–100).</summary>
    public int VideoVolume { get; init => field = Math.Clamp(value, 0, 100); } = 80;

    public bool IsVideoMuted { get; init; }

    /// <summary>İstatistikler bu andan sonrasını sayar; sıfırlamak geçmişi silmez.</summary>
    public DateTimeOffset? StatisticsSince { get; init; }

    /// <summary>Son aramalar, en yenisi başta.</summary>
    public IReadOnlyList<string> RecentSearches { get; init => field = value ?? []; } = [];

    /// <summary>
    /// Şarkı listesi sütunlarının kullanıcının sürükleyerek verdiği genişlikleri (piksel); sırası parça no, ad, sanatçı, albüm,
    /// tür, yayın tarihi, eklenme, favori, süredir. 0 kendiliğinden demektir; boş liste hepsinin kendiliğinden olmasıdır.
    /// </summary>
    public IReadOnlyList<double> SongColumnWidths
    {
        get;
        init => field = value is { Count: 9 } && value.All(width => double.IsFinite(width) && width is >= 0 and <= 4000) ? value : [];
    } = [];

    public StatisticsBoard Statistics { get; init => field = value ?? StatisticsBoard.Default; } = StatisticsBoard.Default;

    public HomeLayout Home { get; init => field = (value ?? HomeLayout.Default).WithNewSections(); } = HomeLayout.Default.WithNewSections();

    public LibraryViewSettings LibraryView { get; init; } = LibraryViewSettings.Default;

    /// <summary>Çöp Kutusu'nun saklama süresi (gün); 0 sınırsız.</summary>
    public int TrashRetentionDays
    {
        get;
        init => field = TrashRules.RetentionChoices.Contains(value) ? value : TrashRules.DefaultRetentionDays;
    } = TrashRules.DefaultRetentionDays;

    /// <summary>Görünen sekmeler, kullanıcının sırasıyla. Hiç kalmazsa varsayılana dönülür.</summary>
    public IReadOnlyList<SidePanelTab> SidePanelTabs
    {
        get;
        init => field = value?.Where(Enum.IsDefined).Distinct().ToList() is { Count: > 0 } tabs
            ? tabs.Count == value.Count ? value : tabs
            : Enum.GetValues<SidePanelTab>();
    } = Enum.GetValues<SidePanelTab>();

    public bool IsNavigationExpanded { get; init; } = true;

    public bool IsSidePanelOpen { get; init; } = true;

    public double SidePanelWidth
    {
        get;
        init => field = Math.Clamp(value, MinSidePanelWidth, MaxSidePanelWidth);
    } = 300;
}
