using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Mulip.Core.Listening;

namespace Mulip.Application.Listening;

/// <param name="Value">Hesap tablosunda kullanılacak çıplak sayı; sürelerde saniye.</param>
/// <param name="Text">Ekrandaki yazılışı.</param>
public sealed record ReportRow(string Name, double Value, string Text);

/// <param name="IsTimeline">Sıralı zaman dizisi sütun grafikle, diğerleri yatay çubukla çizilir.</param>
public sealed record ReportSection(string Title, IReadOnlyList<ReportRow> Rows, bool IsTimeline);

/// <summary>Dışa aktarılan istatistikler; yazılar seçili dilde hazır gelir.</summary>
public sealed record ListeningReport(
    string Title, string Period, IReadOnlyList<ReportRow> Summary, IReadOnlyList<ReportSection> Sections);

/// <summary>Raporun görsel ve PDF hâli.</summary>
public interface IReportRenderer
{
    byte[] ToPdf(ListeningReport report);

    byte[] ToPng(ListeningReport report);
}

/// <summary>Geçmiş CSV'sinin başlıkları, seçili dilde.</summary>
public sealed record HistoryColumns(
    string Date, string Time, string Song, string Artist, string Guests, string Album, string Genres, string Seconds, string Counted, string Yes, string No);

/// <summary>Dinleme verilerinin metin biçimleri. Saatler CSV'de yerel, JSON'da UTC'dir.</summary>
public static class ListeningExport
{
    /// <summary>Hesap tablosunun formül olarak çalıştıracağı ilk karakterler.</summary>
    private static readonly char[] FormulaStarts = ['=', '+', '-', '@', '\t', '\r'];

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static byte[] HistoryCsv(IReadOnlyList<ListeningEvent> events, TimeZoneInfo zone, HistoryColumns columns, char separator)
    {
        var text = new StringBuilder();
        Append(text, separator, columns.Date, columns.Time, columns.Song, columns.Artist, columns.Guests, columns.Album, columns.Genres, columns.Seconds, columns.Counted);
        foreach (var item in events)
        {
            var local = TimeZoneInfo.ConvertTime(item.StartedAt, zone);
            Append(
                text, separator,
                local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), local.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                Safe(item.Song.Title), Safe(item.Song.Artist.Name), Safe(Join(item.Song.Guests)), Safe(item.Song.Album?.Name ?? ""), Safe(Join(item.Song.Genres)),
                Seconds(item.Listened), item.IsCounted() ? columns.Yes : columns.No);
        }

        return Encode(text);
    }

    public static byte[] HistoryJson(IReadOnlyList<ListeningEvent> events) => JsonSerializer.SerializeToUtf8Bytes(
        events.Select(item => new
        {
            item.Id,
            item.SongId,
            StartedAt = item.StartedAt.UtcDateTime,
            EndedAt = item.EndedAt.UtcDateTime,
            ListenedSeconds = Math.Round(item.Listened.TotalSeconds),
            IsCounted = item.IsCounted(),
            End = item.End.ToString(),
            item.Song.Title,
            Artist = item.Song.Artist.Name,
            Guests = item.Song.Guests.Select(guest => guest.Name),
            Album = item.Song.Album?.Name,
            Genres = item.Song.Genres.Select(genre => genre.Name),
        }), Json);

    /// <param name="headers">Bölüm, ad, değer ve yazılışı için başlıklar.</param>
    public static byte[] ReportCsv(ListeningReport report, string summaryTitle, (string Section, string Name, string Value, string Text) headers, char separator)
    {
        var text = new StringBuilder();
        Append(text, separator, headers.Section, headers.Name, headers.Value, headers.Text);
        foreach (var section in report.Sections.Prepend(new ReportSection(summaryTitle, report.Summary, IsTimeline: false)))
        {
            foreach (var row in section.Rows)
            {
                Append(text, separator, Safe(section.Title), Safe(row.Name), row.Value.ToString("0.##", CultureInfo.InvariantCulture), Safe(row.Text));
            }
        }

        return Encode(text);
    }

    public static byte[] ReportJson(ListeningReport report) => JsonSerializer.SerializeToUtf8Bytes(
        new
        {
            report.Title,
            report.Period,
            Summary = report.Summary.Select(ToJson),
            Sections = report.Sections.Select(section => new { section.Title, Rows = section.Rows.Select(ToJson) }),
        }, Json);

    private static object ToJson(ReportRow row) => new { row.Name, Value = Math.Round(row.Value, 2), row.Text };

    private static string Join(IEnumerable<NamedId> names) => string.Join(", ", names.Select(name => name.Name));

    private static string Seconds(TimeSpan time) => Math.Round(time.TotalSeconds).ToString(CultureInfo.InvariantCulture);

    /// <summary>Şarkı adı "=..." ile başlıyorsa hesap tablosu onu formül sanmasın.</summary>
    private static string Safe(string value) => value.Length > 0 && FormulaStarts.Contains(value[0]) ? "'" + value : value;

    private static void Append(StringBuilder text, char separator, params string[] cells) => text.AppendJoin(separator, cells.Select(cell =>
        cell.Contains(separator) || cell.Contains('"') || cell.Contains('\n') || cell.Contains('\r') ? $"\"{cell.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : cell)).Append("\r\n");

    /// <summary>Baştaki işaret olmadan Excel Türkçe harfleri yanlış gösterir.</summary>
    private static byte[] Encode(StringBuilder text) => [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text.ToString())];
}
