using System.Text;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Yazıdaki bir adın açtığı sayfa: şarkı, sanatçı, albüm veya çalma listesi.</summary>
public readonly record struct TextLink(AppPage Page, Guid Id);

/// <summary>Yazının bir parçası; bağlantısı yoksa düz yazıdır.</summary>
public readonly record struct TextPart(string Text, TextLink? Link = null);

/// <summary>Yazıdaki bağlantının yeri.</summary>
public readonly record struct TextLinkRange(int Start, int Length, TextLink Link);

/// <summary>
/// İçindeki şarkı, sanatçı ve albüm adlarına tıklanabilen yazı (özellik turu 2, 12. madde). Örnek: "Ayla, Deniz" yazısında iki ad da
/// kendi sayfasını açar. Satır kayıtları karşılaştırıldığı için eşitlik içeriğe göredir.
/// </summary>
public sealed class LinkedText : IEquatable<LinkedText>
{
    private LinkedText(string text, IReadOnlyList<TextLinkRange> links) => (Text, Links) = (text, links);

    public string Text { get; }

    public IReadOnlyList<TextLinkRange> Links { get; }

    public static LinkedText Plain(string text) => new(text, []);

    /// <summary>Tamamı bağlantı olan yazı.</summary>
    public static LinkedText Of(string text, TextLink link) => new(text, [new(0, text.Length, link)]);

    /// <summary>Parçaları araya <paramref name="separator"/> koyarak birleştirir; boş parçalar atlanır.</summary>
    public static LinkedText Join(string separator, IEnumerable<TextPart> parts)
    {
        var text = new StringBuilder();
        var links = new List<TextLinkRange>();
        foreach (var part in parts.Where(part => part.Text.Length > 0))
        {
            text.Append(text.Length > 0 ? separator : "");
            if (part.Link is { } link)
            {
                links.Add(new(text.Length, part.Text.Length, link));
            }

            text.Append(part.Text);
        }

        return new(text.ToString(), links);
    }

    /// <summary>Bağlantılı yazıları birleştirir; bağlantılar yeni yerlerine kayar.</summary>
    public static LinkedText Join(string separator, IEnumerable<LinkedText> texts)
    {
        var text = new StringBuilder();
        var links = new List<TextLinkRange>();
        foreach (var item in texts.Where(item => item.Text.Length > 0))
        {
            text.Append(text.Length > 0 ? separator : "");
            links.AddRange(item.Links.Select(link => link with { Start = link.Start + text.Length }));
            text.Append(item.Text);
        }

        return new(text.ToString(), links);
    }

    /// <summary>Hazır bir cümlenin içinde geçen adı bağlantı yapar.</summary>
    public static LinkedText Within(string text, string name, TextLink link) =>
        name.Length > 0 && text.IndexOf(name, StringComparison.Ordinal) is >= 0 and var start ? new(text, [new(start, name.Length, link)]) : Plain(text);

    public bool Equals(LinkedText? other) => other is not null && Text == other.Text && Links.SequenceEqual(other.Links);

    public override bool Equals(object? obj) => Equals(obj as LinkedText);

    public override int GetHashCode() => Text.GetHashCode(StringComparison.Ordinal);

    public override string ToString() => Text;
}
