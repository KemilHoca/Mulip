namespace Mulip.Core.Playback;

public enum NormalizationMode
{
    Off,
    Track,
    Album,
}

public enum EqualizerPreset
{
    Normal,
    BassBoost,
    Rock,
    Pop,
    Classical,
    Vocal,
    Custom,
}

/// <summary>Üç bantlı ses dengesi (dB).</summary>
public sealed record EqualizerGains(double Bass, double Mid, double Treble)
{
    public const double Limit = 12;

    public static EqualizerGains Flat { get; } = new(0, 0, 0);

    public bool IsFlat() => this is { Bass: 0, Mid: 0, Treble: 0 };

    public static EqualizerGains For(EqualizerPreset preset) => preset switch
    {
        EqualizerPreset.BassBoost => new(7, 0, 0),
        EqualizerPreset.Rock => new(5, -2, 4),
        EqualizerPreset.Pop => new(-1, 3, 2),
        EqualizerPreset.Classical => new(2, 0, 3),
        EqualizerPreset.Vocal => new(-3, 5, 1),
        _ => Flat,
    };
}

/// <summary>Kullanıcının adlandırıp sakladığı ses dengesi.</summary>
public sealed record EqualizerProfile(Guid Id, string Name, EqualizerGains Gains)
{
    public const int MaxNameLength = 40;
}

/// <summary>Kullanıcının kalıcı ses ayarları.</summary>
public sealed record AudioSettings
{
    public const int MaxCrossfadeSeconds = 12;
    public const int MaxProfiles = 50;

    public static AudioSettings Default { get; } = new();

    public EqualizerPreset Preset { get; init; } = EqualizerPreset.Normal;

    /// <summary>Yalnız <see cref="EqualizerPreset.Custom"/> seçiliyken kullanılır.</summary>
    public EqualizerGains CustomGains { get; init; } = EqualizerGains.Flat;

    public IReadOnlyList<EqualizerProfile> Profiles { get; init => field = value ?? []; } = [];

    /// <summary>Özel dengenin geldiği profil; kaydedilmemişse veya profil silindiyse boştur.</summary>
    public Guid? ProfileId { get; init; }

    public EqualizerProfile? ActiveProfile() =>
        Preset == EqualizerPreset.Custom ? Profiles.FirstOrDefault(profile => profile.Id == ProfileId) : null;

    public AudioSettings WithProfile(EqualizerProfile profile) =>
        this with { Preset = EqualizerPreset.Custom, ProfileId = profile.Id, CustomGains = profile.Gains };

    /// <summary>Kaydırıcı, seçili profili de değiştirir.</summary>
    public AudioSettings WithGains(EqualizerGains gains) => this with
    {
        CustomGains = gains,
        Profiles = ActiveProfile() is { } active
            ? [.. Profiles.Select(profile => profile.Id == active.Id ? profile with { Gains = gains } : profile)]
            : Profiles,
    };


    /// <summary>0 kapalı demektir.</summary>
    public int CrossfadeSeconds
    {
        get;
        init => field = Math.Clamp(value, 0, MaxCrossfadeSeconds);
    }

    /// <summary>1.1.1'den beri kapalı başlar; kullanıcı isterse Ayarlar'dan açar.</summary>
    public NormalizationMode Normalization { get; init; } = NormalizationMode.Off;

    /// <summary>Sol ve sağ kanal birleştirilir; iki hoparlörden aynı ses çıkar. Kapalıyken müzik stereo çalar.</summary>
    public bool IsMono { get; init; }

    public EqualizerGains ActiveGains() => Preset == EqualizerPreset.Custom ? CustomGains : EqualizerGains.For(Preset);
}
