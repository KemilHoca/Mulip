using System.Text.RegularExpressions;

namespace Mulip.Core.Lyrics;

/// <param name="Start">Satırın başladığı an; eşlenmemişse boş.</param>
public sealed partial record LyricsLine(TimeSpan? Start, string Text)
{
    /// <summary>Kelime kelime eşlenmiş LRC'deki ara zamanlar ekranda gösterilmez, ama dışa aktarırken korunur.</summary>
    public string DisplayText => Text.Contains('<') ? WordTime().Replace(Text, "").Trim() : Text;

    [GeneratedRegex(@"<\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?>")]
    private static partial Regex WordTime();
}

/// <summary>Bir söz sürümünün satırları. Değişmezdir; düzenleme yeni kopya üretir.</summary>
/// <param name="Tags">LRC başlığındaki bilgiler (ör. <c>[ar:…]</c>), geldikleri gibi.</param>
public sealed record LyricsText(IReadOnlyList<LyricsLine> Lines, IReadOnlyList<string> Tags)
{
    public static LyricsText Empty { get; } = new([], []);

    public bool IsSynced => Lines.Any(line => line.Start is not null);

    public bool IsEmpty => Lines.All(line => string.IsNullOrWhiteSpace(line.Text));

    /// <returns>Söylenen satırın sırası; daha başlamadıysa -1. Satırların zaman sırasında olması gerekmez.</returns>
    public int ActiveLineAt(TimeSpan position)
    {
        var (active, latest) = (-1, TimeSpan.MinValue);
        for (var i = 0; i < Lines.Count; i++)
        {
            if (Lines[i].Start is { } start && start <= position && start >= latest)
            {
                (active, latest) = (i, start);
            }
        }

        return active;
    }

    public string ToPlainText() => string.Join('\n', Lines.Select(line => line.DisplayText));

    public bool Equals(LyricsText? other) => other is not null && Lines.SequenceEqual(other.Lines) && Tags.SequenceEqual(other.Tags);

    public override int GetHashCode() => HashCode.Combine(Lines.Count, Tags.Count, Lines.FirstOrDefault());
}
