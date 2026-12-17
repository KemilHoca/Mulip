using Mulip.Application.Listening;
using SkiaSharp;

namespace Mulip.Infrastructure.Media;

/// <summary>İstatistik raporunu A4 PDF veya tek uzun PNG olarak çizer. Açık zeminlidir; yazıcıda da okunur.</summary>
/// <param name="openFont">Uygulamanın yazı tipi; bulunamazsa sistemin yazı tipi kullanılır.</param>
public sealed class ReportRenderer(Func<bool, Stream?> openFont) : IReportRenderer
{
    private const float Width = 595;
    private const float PageHeight = 842;
    private const float Margin = 40;
    private const float ContentWidth = Width - (2 * Margin);
    private const float RowHeight = 20;
    private const float TimelineHeight = 130;
    private const float NameWidth = 190;
    private const float ValueWidth = 90;
    private const float PngScale = 2;
    private const int SummaryColumns = 5;

    private static readonly SKColor Ink = SKColor.Parse("#111827");
    private static readonly SKColor Muted = SKColor.Parse("#4B5563");
    private static readonly SKColor Line = SKColor.Parse("#D6DBE3");
    private static readonly SKColor Accent = SKColor.Parse("#00A878");

    public byte[] ToPdf(ListeningReport report)
    {
        using var fonts = new Fonts(openFont);
        using var output = new MemoryStream();
        using (var document = SKDocument.CreatePdf(output, new SKDocumentPdfMetadata { Title = report.Title, Creator = "Mulip" }))
        {
            SKCanvas? canvas = null;
            var y = float.MaxValue;
            foreach (var (height, draw) in Blocks(report, fonts))
            {
                // Sığmayan bölüm sonraki sayfaya geçer; hiçbir satır ikiye bölünmez.
                if (y + height > PageHeight - Margin)
                {
                    if (canvas is not null)
                    {
                        document.EndPage();
                    }

                    canvas = document.BeginPage(Width, PageHeight);
                    y = Margin;
                }

                draw(canvas!, y);
                y += height;
            }

            document.EndPage();
            document.Close();
        }

        return output.ToArray();
    }

    public byte[] ToPng(ListeningReport report)
    {
        using var fonts = new Fonts(openFont);
        var blocks = Blocks(report, fonts).ToList();
        var height = blocks.Sum(block => block.Height) + (2 * Margin);
        using var surface = SKSurface.Create(new SKImageInfo((int)(Width * PngScale), (int)Math.Ceiling(height * PngScale)))
            ?? throw new IOException("Görsel oluşturulamadı.");
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        canvas.Scale(PngScale);
        var y = Margin;
        foreach (var (blockHeight, draw) in blocks)
        {
            draw(canvas, y);
            y += blockHeight;
        }

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static IEnumerable<(float Height, Action<SKCanvas, float> Draw)> Blocks(ListeningReport report, Fonts fonts)
    {
        yield return (58, (canvas, y) =>
        {
            Text(canvas, report.Title, Margin, y + 22, fonts.Bold(22), Ink);
            Text(canvas, report.Period, Margin, y + 42, fonts.Regular(11), Muted);
        });

        foreach (var row in report.Summary.Chunk(SummaryColumns))
        {
            yield return (52, (canvas, y) =>
            {
                for (var i = 0; i < row.Length; i++)
                {
                    var x = Margin + (i * ContentWidth / SummaryColumns);
                    Text(canvas, Fit(row[i].Name, fonts.Regular(10), (ContentWidth / SummaryColumns) - 8), x, y + 12, fonts.Regular(10), Muted);
                    Text(canvas, row[i].Text, x, y + 32, fonts.Bold(16), Ink);
                }
            });
        }

        foreach (var section in report.Sections)
        {
            // Başlık, ilk satırından ayrı sayfada kalmaz.
            var first = section.IsTimeline ? TimelineHeight : RowHeight;
            yield return (34 + first, (canvas, y) =>
            {
                Text(canvas, section.Title, Margin, y + 22, fonts.Bold(13), Ink);
                if (section.IsTimeline)
                {
                    Timeline(canvas, y + 34, section, fonts);
                }
                else if (section.Rows.Count > 0)
                {
                    Bar(canvas, y + 34, section, 0, fonts);
                }
            });

            for (var i = 1; i < section.Rows.Count && !section.IsTimeline; i++)
            {
                var index = i;
                yield return (RowHeight, (canvas, y) => Bar(canvas, y, section, index, fonts));
            }
        }
    }

    private static void Bar(SKCanvas canvas, float y, ReportSection section, int index, Fonts fonts)
    {
        var row = section.Rows[index];
        var max = Math.Max(1, section.Rows.Max(item => item.Value));
        Text(canvas, Fit(row.Name, fonts.Regular(10), NameWidth - 10), Margin, y + 13, fonts.Regular(10), Ink);
        var width = Math.Max(2, (float)(row.Value / max) * (ContentWidth - NameWidth - ValueWidth));
        using var paint = new SKPaint { Color = Accent, IsAntialias = true };
        canvas.DrawRoundRect(Margin + NameWidth, y + 4, width, 11, 3, 3, paint);
        Text(canvas, row.Text, Margin + NameWidth + width + 8, y + 13, fonts.Regular(10), Muted);
    }

    private static void Timeline(SKCanvas canvas, float y, ReportSection section, Fonts fonts)
    {
        const float labels = 18;
        var (bottom, height) = (y + TimelineHeight - labels, TimelineHeight - labels - 16);
        using var line = new SKPaint { Color = Line, StrokeWidth = 0.75f, IsAntialias = true };
        canvas.DrawLine(Margin, bottom, Margin + ContentWidth, bottom, line);
        if (section.Rows.Count == 0)
        {
            return;
        }

        var highest = section.Rows.MaxBy(row => row.Value)!;
        var max = Math.Max(1, highest.Value);
        var slot = ContentWidth / section.Rows.Count;
        var width = Math.Max(0.5f, Math.Min(22, slot * 0.8f));
        using var paint = new SKPaint { Color = Accent, IsAntialias = true };
        var font = fonts.Regular(8);
        var every = Math.Max(1, (int)Math.Ceiling((section.Rows.Max(row => font.MeasureText(row.Name)) + 8) / slot));
        for (var i = 0; i < section.Rows.Count; i++)
        {
            var row = section.Rows[i];
            var (center, bar) = (Margin + ((i + 0.5f) * slot), (float)(row.Value / max) * height);
            if (row.Value > 0)
            {
                canvas.DrawRect(center - (width / 2), bottom - bar, width, bar, paint);
            }

            if (i % every == 0)
            {
                var label = font.MeasureText(row.Name);
                Text(canvas, row.Name, Math.Clamp(center - (label / 2), Margin, Margin + ContentWidth - label), bottom + 12, font, Muted);
            }

            // Ölçek tek bir etiketle anlaşılır: en yüksek sütunun değeri.
            if (ReferenceEquals(row, highest) && row.Value > 0)
            {
                var value = font.MeasureText(row.Text);
                Text(canvas, row.Text, Math.Clamp(center - (value / 2), Margin, Margin + ContentWidth - value), bottom - bar - 4, font, Ink);
            }
        }
    }

    private static void Text(SKCanvas canvas, string text, float x, float y, SKFont font, SKColor color)
    {
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        canvas.DrawText(text, x, y, SKTextAlign.Left, font, paint);
    }

    private static string Fit(string text, SKFont font, float width)
    {
        if (font.MeasureText(text) <= width)
        {
            return text;
        }

        var length = text.Length;
        while (length > 1 && font.MeasureText(text[..length] + "…") > width)
        {
            length--;
        }

        return text[..length] + "…";
    }

    /// <summary>Rapor boyunca aynı yazı tipleri kullanılır.</summary>
    private sealed class Fonts : IDisposable
    {
        private readonly SKTypeface _regular;
        private readonly SKTypeface _bold;
        private readonly Dictionary<(bool, float), SKFont> _fonts = [];

        public Fonts(Func<bool, Stream?> open)
        {
            _regular = Load(open, isBold: false);
            _bold = Load(open, isBold: true);
        }

        public SKFont Regular(float size) => Get(isBold: false, size);

        public SKFont Bold(float size) => Get(isBold: true, size);

        public void Dispose()
        {
            foreach (var font in _fonts.Values)
            {
                font.Dispose();
            }

            _regular.Dispose();
            _bold.Dispose();
        }

        private SKFont Get(bool isBold, float size) => _fonts.TryGetValue((isBold, size), out var font)
            ? font
            : _fonts[(isBold, size)] = new SKFont(isBold ? _bold : _regular, size);

        private static SKTypeface Load(Func<bool, Stream?> open, bool isBold)
        {
            using var stream = open(isBold);
            return (stream is null ? null : SKTypeface.FromStream(stream))
                ?? SKTypeface.FromFamilyName(null, isBold ? SKFontStyle.Bold : SKFontStyle.Normal);
        }
    }
}
