using System.Globalization;

namespace Mulip.Core.Library;

/// <summary>Şarkı süresi: en az 1 saniye, en çok 23:59:59. <c>d:ss</c> veya <c>s:dd:ss</c> biçiminde yazılır.</summary>
public readonly record struct SongDuration : IComparable<SongDuration>
{
    public const int MaxSeconds = (24 * 60 * 60) - 1;

    private readonly int _totalSeconds;

    public SongDuration(int totalSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(totalSeconds, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(totalSeconds, MaxSeconds);
        _totalSeconds = totalSeconds;
    }

    public int TotalSeconds => _totalSeconds;

    public static bool TryParse(string? text, out SongDuration duration)
    {
        duration = default;
        var parts = (text ?? "").Trim().Split(':');
        if (parts.Length is not (2 or 3))
        {
            return false;
        }

        var total = 0;
        for (var index = 0; index < parts.Length; index++)
        {
            // İlk bölüm 1-2 haneli, diğerleri tam 2 haneli olmalı; eksi işareti ve harf kabul edilmez.
            var isFirst = index == 0;
            var part = parts[index];
            if ((isFirst ? part.Length is not (1 or 2) : part.Length != 2)
                || !int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                || value > (isFirst && parts.Length == 3 ? 23 : 59))
            {
                return false;
            }

            total = (total * 60) + value;
        }

        if (total == 0)
        {
            return false;
        }

        duration = new SongDuration(total);
        return true;
    }

    public int CompareTo(SongDuration other) => _totalSeconds.CompareTo(other._totalSeconds);

    public override string ToString()
    {
        var (hours, minutes, seconds) = (_totalSeconds / 3600, _totalSeconds / 60 % 60, _totalSeconds % 60);
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes}:{seconds:00}");
    }
}
