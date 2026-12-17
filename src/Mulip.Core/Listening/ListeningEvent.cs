using Mulip.Core.Library;

namespace Mulip.Core.Listening;

/// <summary>Dinlemenin nasıl bittiği.</summary>
public enum ListeningEnd
{
    /// <summary>Şarkı sonuna kadar çaldı.</summary>
    Finished,

    /// <summary>Kullanıcı başka şarkıya geçti.</summary>
    Skipped,

    /// <summary>Kuyruk veya uygulama kapandı.</summary>
    Stopped,

    /// <summary>Uygulama beklenmedik biçimde kapandı; son saklanan süre geçerlidir.</summary>
    Interrupted,
}

/// <summary>Ad ve kimlik; kayıt sonradan silinse de geçmişte adı kalır.</summary>
public sealed record NamedId(Guid Id, string Name);

/// <summary>Şarkının dinlendiği andaki bilgileri.</summary>
public sealed record ListeningSnapshot
{
    public required string Title { get; init; }

    public required TimeSpan Duration { get; init; }

    public required NamedId Artist { get; init; }

    public IReadOnlyList<NamedId> Guests { get; init; } = [];

    public NamedId? Album { get; init; }

    public IReadOnlyList<NamedId> Genres { get; init; } = [];
}

/// <summary>Tek bir dinleme denemesi. Değişmez; aynı şarkının tekrarı ayrı olaydır.</summary>
public sealed record ListeningEvent
{
    public required Guid Id { get; init; }

    public required Guid SongId { get; init; }

    public required DateTimeOffset StartedAt { get; init; }

    public required DateTimeOffset EndedAt { get; init; }

    /// <summary>Gerçekten duyulan süre; duraklatılan ve atlanan bölümler girmez.</summary>
    public required TimeSpan Listened { get; init; }

    public TimeSpan StartPosition { get; init; }

    public TimeSpan EndPosition { get; init; }

    public required ListeningEnd End { get; init; }

    public required ListeningSnapshot Song { get; init; }

    /// <summary>Dinlenme sayısına girer mi?</summary>
    public bool IsCounted() => ListeningRules.IsCounted(Listened, Song.Duration);

    /// <summary>Kullanıcının yerel saatine göre dinlemenin günü; başladığı gün geçerlidir.</summary>
    public DateOnly DayIn(TimeZoneInfo zone) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(StartedAt, zone).DateTime);
}

public static class ListeningRules
{
    private static readonly TimeSpan ShortSong = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan Threshold = TimeSpan.FromSeconds(30);

    /// <summary>Bundan kısa deneme, düğmeye basıp geçmektir; geçmişe yazılmaz.</summary>
    public static readonly TimeSpan MinRecorded = TimeSpan.FromSeconds(1);

    /// <summary>En az 30 saniye; 60 saniyeden kısa şarkıda en az yarısı (Belge 01 §14).</summary>
    public static bool IsCounted(TimeSpan listened, TimeSpan duration) =>
        duration > TimeSpan.Zero && duration < ShortSong ? listened >= duration / 2 : listened >= Threshold;
}
