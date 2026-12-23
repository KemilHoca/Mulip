using System.Text;
using System.Text.RegularExpressions;
using Mulip.Core.Preferences;

namespace Mulip.Desktop.Services;

public enum ChangeLineKind
{
    Topic,
    Group,
    Item,
    Text,
}

/// <param name="Text">İçinde kalın yerler <c>**</c> arasında durur; görünüm bunları kalın çizer.</param>
public sealed record ChangeLine(ChangeLineKind Kind, string Text)
{
    public bool IsTopic => Kind == ChangeLineKind.Topic;

    public bool IsGroup => Kind == ChangeLineKind.Group;

    public bool IsItem => Kind == ChangeLineKind.Item;

    public bool IsText => Kind == ChangeLineKind.Text;
}

public sealed record VersionChanges(string Version, IReadOnlyList<ChangeLine> Lines);

/// <summary>
/// Hakkında sayfasından açılan ayrıntılı notlar. Türkçesi kök dizindeki <c>Güncelleme Notları.md</c> dosyasının kendisidir (GitHub'da
/// görünenle aynı), İngilizcesi <c>Resources/Changes.en.md</c>. Okunan yazım: <c>## sürüm</c>, <c>### konu</c>, tek başına
/// <c>**ara başlık**</c>, <c>- madde</c> ve düz paragraf. İlk sürümden önceki satırlar GitHub içindir, atlanır.
/// </summary>
public static partial class ReleaseChanges
{
    public static IReadOnlyList<VersionChanges> Read(UiLanguage language)
    {
        var name = $"Changes.{(language == UiLanguage.Turkish ? "tr" : "en")}.md";
        using var stream = typeof(ReleaseChanges).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Sürüm notları bulunamadı: {name}");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Parse(ShortcutText.For(reader.ReadToEnd()));
    }

    internal static IReadOnlyList<VersionChanges> Parse(string text)
    {
        var versions = new List<(string Version, List<ChangeLine> Lines)>();
        foreach (var line in text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                versions.Add((line[3..], []));
            }
            else if (versions.Count > 0)
            {
                versions[^1].Lines.Add(ParseLine(line));
            }
        }

        return [.. versions.Select(version => new VersionChanges(version.Version, version.Lines))];
    }

    private static ChangeLine ParseLine(string line)
    {
        if (line.StartsWith("### ", StringComparison.Ordinal))
        {
            return new(ChangeLineKind.Topic, line[4..]);
        }

        if (GroupPattern().Match(line) is { Success: true } group)
        {
            return new(ChangeLineKind.Group, group.Groups[1].Value);
        }

        var plain = LinkPattern().Replace(line, "$1").Replace("`", string.Empty, StringComparison.Ordinal);
        return plain.StartsWith("- ", StringComparison.Ordinal) ? new(ChangeLineKind.Item, plain[2..]) : new(ChangeLineKind.Text, plain);
    }

    [GeneratedRegex(@"^\*\*([^*]+)\*\*$")]
    private static partial Regex GroupPattern();

    [GeneratedRegex(@"\[([^\]]+)\]\([^)]+\)")]
    private static partial Regex LinkPattern();
}
