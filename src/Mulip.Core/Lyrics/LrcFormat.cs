using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Mulip.Core.Lyrics;

/// <summary>LRC dosyası okuma ve yazma. Tanınmayan hiçbir satır atılmaz; anlaşılamayan bölüm söz metni olarak kalır.</summary>
public static partial class LrcFormat
{
    private static readonly HashSet<string> KnownTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "ar", "ti", "al", "au", "by", "re", "ve", "tool", "length", "la", "lang", "language", "id", "lr", "encoding", "#",
    };

    /// <summary>Zaman damgası olmayan metin düz söz olarak okunur.</summary>
    public static LyricsText Parse(string content)
    {
        var tags = new List<string>();
        var offset = TimeSpan.Zero;
        var hasRepeats = false;

        // Zamansız satır, sıralamada kendinden önceki satırla birlikte taşınır.
        var groups = new List<(TimeSpan? Start, List<LyricsLine> Lines)>();
        foreach (var line in SplitLines(content))
        {
            if (TryReadTag(line, out var name, out var value))
            {
                if (name.Equals("offset", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var milliseconds))
                {
                    offset = TimeSpan.FromMilliseconds(milliseconds);
                    continue;
                }

                if (KnownTags.Contains(name))
                {
                    tags.Add(line);
                    continue;
                }
            }

            var (times, text) = ReadTimes(line);
            if (times.Count == 0)
            {
                if (groups.Count == 0)
                {
                    groups.Add((null, []));
                }

                groups[^1].Lines.Add(new LyricsLine(null, line));
                continue;
            }

            hasRepeats |= times.Count > 1;
            groups.AddRange(times.Select(time => ((TimeSpan?)time, new List<LyricsLine> { new(time, text) })));
        }

        // Nakarat gibi tek satırda yazılmış zamanlar yerlerine dağıtılır; diğer dosyaların sırasına dokunulmaz.
        var ordered = hasRepeats ? groups.OrderBy(group => group.Start ?? TimeSpan.MinValue) : groups.AsEnumerable();

        // Artı değerli offset sözleri öne alır.
        return new(
            [.. ordered.SelectMany(group => group.Lines).Select(line => line.Start is { } start
                ? line with { Start = start > offset ? start - offset : TimeSpan.Zero }
                : line)],
            tags);
    }

    public static string Write(LyricsText lyrics)
    {
        var builder = new StringBuilder();
        foreach (var tag in lyrics.Tags)
        {
            builder.Append(tag).Append("\r\n");
        }

        foreach (var line in lyrics.Lines)
        {
            if (line.Start is { } start)
            {
                builder.Append('[').Append(FormatTime(start)).Append(']');
            }

            builder.Append(line.Text).Append("\r\n");
        }

        return builder.ToString();
    }

    /// <summary><c>dk:sn.ss</c>; binde birlik hassasiyet varsa üç basamak.</summary>
    public static string FormatTime(TimeSpan time)
    {
        var milliseconds = (long)Math.Round(Math.Max(0, time.TotalMilliseconds));
        var (minutes, rest) = (milliseconds / 60_000, milliseconds % 60_000);
        var fraction = rest % 10 == 0
            ? (rest % 1000 / 10).ToString("00", CultureInfo.InvariantCulture)
            : (rest % 1000).ToString("000", CultureInfo.InvariantCulture);
        return string.Create(CultureInfo.InvariantCulture, $"{minutes:00}:{rest / 1000:00}.{fraction}");
    }

    /// <summary>Kullanıcının yazdığı zamanı okur: <c>1:23</c>, <c>01:23.45</c>, <c>1:02:03</c>.</summary>
    public static bool TryParseTime(string text, out TimeSpan time)
    {
        time = default;
        var match = TypedTime().Match(text.Trim().Replace(',', '.'));
        if (!match.Success)
        {
            return false;
        }

        var hours = match.Groups["h"].Success ? Number(match.Groups["h"]) : 0;
        time = ToTime((hours * 60) + Number(match.Groups["m"]), Number(match.Groups["s"]), match.Groups["f"].Value);
        return true;
    }

    internal static IEnumerable<string> SplitLines(string text) =>
        text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n').Select(line => line.TrimEnd()).SkipWhile(line => line.Length == 0);

    private static (List<TimeSpan> Times, string Text) ReadTimes(string line)
    {
        var times = new List<TimeSpan>();
        var position = 0;
        while (LineTime().Match(line, position) is { Success: true } match)
        {
            times.Add(ToTime(Number(match.Groups["m"]), Number(match.Groups["s"]), match.Groups["f"].Value));
            position = match.Index + match.Length;
        }

        return (times, line[position..].Trim());
    }

    private static bool TryReadTag(string line, out string name, out string value)
    {
        var match = Tag().Match(line);
        (name, value) = (match.Groups["name"].Value, match.Groups["value"].Value.Trim());
        return match.Success;
    }

    private static int Number(Group group) => int.Parse(group.ValueSpan, CultureInfo.InvariantCulture);

    private static TimeSpan ToTime(int minutes, int seconds, string fraction) => TimeSpan.FromMilliseconds(
        (minutes * 60_000L) + (seconds * 1000L)
        + (fraction.Length == 0 ? 0 : int.Parse(fraction.PadRight(3, '0'), CultureInfo.InvariantCulture)));

    [GeneratedRegex(@"\G\s*\[(?<m>\d{1,3}):(?<s>[0-5]?\d)(?:[.:](?<f>\d{1,3}))?\]")]
    private static partial Regex LineTime();

    [GeneratedRegex(@"^\s*\[(?<name>[A-Za-z#]+):(?<value>.*)\]\s*$")]
    private static partial Regex Tag();

    [GeneratedRegex(@"^(?:(?<h>\d{1,2}):(?=\d{1,2}:))?(?<m>\d{1,3}):(?<s>[0-5]\d)(?:\.(?<f>\d{1,3}))?$")]
    private static partial Regex TypedTime();
}
