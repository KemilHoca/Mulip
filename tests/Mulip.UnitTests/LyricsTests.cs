using System.Text;
using Mulip.Application.Lyrics;
using Mulip.Core.Lyrics;

namespace Mulip.UnitTests;

public sealed class LyricsTests
{
    [Fact]
    public void Lrc_is_read_and_written_without_loss()
    {
        const string source = "[ar:Şule]\r\n[00:01.50]Birinci\r\n[00:04.123]İkinci\r\n\r\n[01:05.00]<01:05.00>Üçüncü <01:06.00>satır\r\n[Nakarat: iki kez]\r\n";
        var lyrics = LrcFormat.Parse(source);

        Assert.Equal(["[ar:Şule]"], lyrics.Tags);
        Assert.Equal(
            [(1500, "Birinci"), (4123, "İkinci"), (-1, ""), (65000, "Üçüncü satır"), (-1, "[Nakarat: iki kez]")],
            lyrics.Lines.Select(line => ((int)(line.Start?.TotalMilliseconds ?? -1), line.DisplayText)));
        Assert.Equal(source, LrcFormat.Write(lyrics));
        Assert.Equal(lyrics, LrcFormat.Parse(LrcFormat.Write(lyrics)));
        Assert.Equal("Birinci\nİkinci\n\nÜçüncü satır\n[Nakarat: iki kez]", lyrics.ToPlainText());
    }

    [Fact]
    public void Repeated_times_and_offset_are_applied()
    {
        var lyrics = LrcFormat.Parse("[offset:+500]\n[00:10.00][00:30.00]Nakarat\nikinci ses\n[00:20]Kıta\n[00:00.20]Giriş");
        Assert.Equal(
            [(0, "Giriş"), (9500, "Nakarat"), (19500, "Kıta"), (29500, "Nakarat"), (-1, "ikinci ses")],
            lyrics.Lines.Select(line => ((int)(line.Start?.TotalMilliseconds ?? -1), line.Text)));
        Assert.Equal(-1, new LyricsText([new(TimeSpan.FromSeconds(1), "a")], []).ActiveLineAt(TimeSpan.Zero));
        Assert.Equal(2, lyrics.ActiveLineAt(TimeSpan.FromSeconds(25)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("[")]
    [InlineData("[00:99.00]geçersiz")]
    [InlineData("[99999:00]çok büyük")]
    [InlineData("[00:01.00")]
    [InlineData("[]]][[00:01]")]
    public void Broken_lines_stay_as_text(string source)
    {
        var lyrics = LrcFormat.Parse(source);
        Assert.False(lyrics.IsSynced);
        Assert.Equal(source.Trim('\n'), lyrics.ToPlainText());
    }

    [Theory]
    [InlineData("1:23", 83000)]
    [InlineData(" 01:23,5 ", 83500)]
    [InlineData("1:02:03.045", 3723045)]
    [InlineData("75:00", 4500000)]
    [InlineData("1:60", null)]
    [InlineData("abc", null)]
    [InlineData("-1:00", null)]
    public void Typed_times_are_checked(string text, int? milliseconds) =>
        Assert.Equal(milliseconds, LrcFormat.TryParseTime(text, out var time) ? (int)time.TotalMilliseconds : null);

    [Fact]
    public void Text_files_keep_turkish_letters_in_every_encoding()
    {
        const string text = "Çığlık öğüt şİı";
        var old = CodePagesEncodingProvider.Instance.GetEncoding(1254)!;
        foreach (var encoding in new[] { new UTF8Encoding(false), new UTF8Encoding(true), Encoding.Unicode, Encoding.BigEndianUnicode, old })
        {
            Assert.Equal(text, LyricsService.Decode([.. encoding.GetPreamble(), .. encoding.GetBytes(text)]));
        }
    }

    [Fact]
    public void Editor_changes_one_time_only_and_keeps_times_when_text_is_corrected()
    {
        var editor = new LyricsEditor(LrcFormat.Parse("[00:01.00]bir\n[00:02.00]iki\n[00:03.00]üç\n[00:04.00]dört"));
        editor.SetTime(1, TimeSpan.FromSeconds(2.5));
        Assert.Equal("1 2,5 3 4", Times(editor));
        editor.SetTime(1, null);
        Assert.Equal("1 - 3 4", Times(editor));
        editor.Undo();
        Assert.Equal("1 2,5 3 4", Times(editor));

        // Düzeltilen satır zamanını korur; araya giren yeni satır zamansız gelir, silinen yalnız kendini götürür.
        editor.ReplaceText("bir\nİKİ\nüç\nara\ndört");
        Assert.Equal("1 2,5 3 - 4", Times(editor));
        editor.ReplaceText("bir\nüç\nara\ndört");
        Assert.Equal("1 3 - 4", Times(editor));
        editor.Undo();
        editor.Undo();
        editor.Redo();
        Assert.Equal("1 2,5 3 - 4", Times(editor));
        Assert.True(editor.CanRedo);
        editor.ClearTimes();
        Assert.False(editor.Current.IsSynced);
        Assert.False(editor.CanRedo);
        while (editor.CanUndo)
        {
            editor.Undo();
        }

        Assert.False(editor.IsChanged);
    }

    private static string Times(LyricsEditor editor) => string.Join(' ', editor.Current.Lines.Select(line =>
        line.Start is { } start ? start.TotalSeconds.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) : "-"));
}
