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

/// <summary>Kullanıcının kalıcı ses ayarları.</summary>
public sealed record AudioSettings
{
    public const int MaxCrossfadeSeconds = 12;

    public static AudioSettings Default { get; } = new();

    public EqualizerPreset Preset { get; init; } = EqualizerPreset.Normal;

    /// <summary>Yalnız <see cref="EqualizerPreset.Custom"/> seçiliyken kullanılır.</summary>
    public EqualizerGains CustomGains { get; init; } = EqualizerGains.Flat;

    /// <summary>0 kapalı demektir.</summary>
    public int CrossfadeSeconds
    {
        get;
        init => field = Math.Clamp(value, 0, MaxCrossfadeSeconds);
    }

    public NormalizationMode Normalization { get; init; } = NormalizationMode.Track;

    public EqualizerGains ActiveGains() => Preset == EqualizerPreset.Custom ? CustomGains : EqualizerGains.For(Preset);
}
