using System.Text;
using Mulip.Core.Preferences;

namespace Mulip.Desktop.Services;

public sealed record HelpSection(string Title, IReadOnlyList<HelpTopic> Topics);

/// <param name="IsOpen">Arama sonucu olarak gösterilen konu açık gelir.</param>
public sealed record HelpTopic(string Title, IReadOnlyList<HelpBlock> Blocks, bool IsOpen = false)
{
    public string PlainText => string.Join(" ", Blocks.Select(block => $"{block.Lead} {block.Text}"));
}

/// <param name="Lead">Adım numarası, madde işareti veya kısayol tuşu; düz paragrafta boştur.</param>
/// <param name="IsKey">Satır bir klavye kısayoludur.</param>
public sealed record HelpBlock(string? Lead, string Text, bool IsKey = false)
{
    public bool HasMark => Lead is not null && !IsKey;
}

/// <summary>
/// Kılavuzun metni <c>Resources/Guide.tr.md</c> ve <c>Guide.en.md</c> dosyalarındadır. Yalnız şu yazım kullanılır:
/// <c># bölüm</c>, <c>## konu</c>, <c>1. adım</c>, <c>- madde</c>, <c>`tuş` açıklama</c> ve düz paragraf.
/// </summary>
public static class HelpGuide
{
    public static IReadOnlyList<HelpSection> Read(UiLanguage language) => Read("Guide", language);

    /// <summary>
    /// Uygulamada gösterilen kısa sürüm notları (<c>Resources/Notes.*.md</c>): her bölüm bir sürümdür, en yenisi en üsttedir.
    /// Yalnız son iki sürüm yazılır; ayrıntılısı kök dizindeki <c>Güncelleme Notları.md</c> dosyasındadır.
    /// </summary>
    public static IReadOnlyList<HelpSection> ReadNotes(UiLanguage language) => Read("Notes", language);

    private static IReadOnlyList<HelpSection> Read(string file, UiLanguage language)
    {
        var name = $"{file}.{(language == UiLanguage.Turkish ? "tr" : "en")}.md";
        using var stream = typeof(HelpGuide).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Kılavuz bulunamadı: {name}");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Parse(ShortcutText.For(reader.ReadToEnd()));
    }

    internal static IReadOnlyList<HelpSection> Parse(string text)
    {
        var sections = new List<(string Title, List<(string Title, List<HelpBlock> Blocks)> Topics)>();
        foreach (var line in text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0))
        {
            if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                sections.Add((line[2..], []));
            }
            else if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                sections[^1].Topics.Add((line[3..], []));
            }
            else
            {
                sections[^1].Topics[^1].Blocks.Add(ParseBlock(line));
            }
        }

        return
        [
            .. sections.Select(section => new HelpSection(
                section.Title, [.. section.Topics.Select(topic => new HelpTopic(topic.Title, topic.Blocks))])),
        ];
    }

    private static HelpBlock ParseBlock(string line)
    {
        if (line.StartsWith("- ", StringComparison.Ordinal))
        {
            return new HelpBlock("•", line[2..]);
        }

        if (line[0] == '`' && line.IndexOf('`', 1) is > 0 and var end)
        {
            return new HelpBlock(line[1..end], line[(end + 1)..].Trim(), IsKey: true);
        }

        var dot = line.IndexOf(". ", StringComparison.Ordinal);
        return dot is > 0 and < 3 && line[..dot].All(char.IsAsciiDigit)
            ? new HelpBlock(line[..(dot + 1)], line[(dot + 2)..])
            : new HelpBlock(null, line);
    }
}
