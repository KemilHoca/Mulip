using System.Text;

namespace Mulip.Desktop.Services;

/// <param name="Name">Bileşenin veya aynı metni paylaşan bileşenlerin adı ve sürümü.</param>
public sealed record LicenseText(string Name, IReadOnlyList<string> Lines)
{
    public override string ToString() => Name;
}

/// <summary>
/// Uygulamayla dağıtılan bileşenlerin lisansları. Metin <c>Resources/Licenses.txt</c> dosyasındadır;
/// <c>tools/licenses/Generate.cs</c> üretir.
/// </summary>
public static class LicenseTexts
{
    private static readonly string Separator = new('=', 100);

    public static IReadOnlyList<LicenseText> Read()
    {
        using var stream = typeof(LicenseTexts).Assembly.GetManifestResourceStream("Licenses.txt")
            ?? throw new InvalidOperationException("Lisans metni bulunamadı.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var lines = reader.ReadToEnd().ReplaceLineEndings("\n").Split('\n');

        // Bileşenin adı iki ayırıcı satırın arasındadır.
        var starts = Enumerable.Range(0, lines.Length - 2).Where(index => lines[index] == Separator && lines[index + 2] == Separator).ToList();
        return
        [
            .. starts.Select((start, index) => new LicenseText(
                lines[start + 1], lines[(start + 4)..(index + 1 < starts.Count ? starts[index + 1] : lines.Length)])),
        ];
    }
}
