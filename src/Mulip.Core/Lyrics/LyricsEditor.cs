namespace Mulip.Core.Lyrics;

/// <summary>
/// Söz düzenleyicisinin durumu ve kendi geri alma geçmişi. Bir satırın zamanını değiştirmek diğerlerine dokunmaz.
/// </summary>
public sealed class LyricsEditor(LyricsText original)
{
    private const int HistoryLimit = 200;

    private readonly LyricsText _original = original;
    private readonly List<LyricsText> _undo = [];
    private readonly List<LyricsText> _redo = [];

    public LyricsText Current { get; private set; } = original;

    public bool IsChanged => !Current.Equals(_original);

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public void SetTime(int line, TimeSpan? time)
    {
        if (line >= 0 && line < Current.Lines.Count)
        {
            ReplaceLine(line, Current.Lines[line] with { Start = time < TimeSpan.Zero ? TimeSpan.Zero : time });
        }
    }

    public void SetText(int line, string text) =>
        ReplaceLine(line, Current.Lines[line] with { Text = text.ReplaceLineEndings(" ").TrimEnd() });

    public void InsertLine(int index) =>
        Change([.. Current.Lines.Take(index), new LyricsLine(null, ""), .. Current.Lines.Skip(index)]);

    public void RemoveLine(int index) => Change([.. Current.Lines.Where((_, i) => i != index)]);

    /// <summary>Başka bir dosyadan gelen sözü koyar; geri alınabilir.</summary>
    public void Replace(LyricsText text) => Change(text);

    public void ClearTimes() => Change([.. Current.Lines.Select(line => line with { Start = null })]);

    /// <summary>
    /// Metnin tamamını değiştirir. Aynı kalan satırlar zamanını korur; yalnız yazımı düzeltilen satır da (çevresi aynıysa)
    /// zamanını kaybetmez.
    /// </summary>
    public void ReplaceText(string text)
    {
        var old = Current.Lines;
        var updated = LrcFormat.SplitLines(text).ToList();
        var matches = LongestCommonLines([.. old.Select(line => line.Text)], updated);
        var result = new List<LyricsLine>();
        var (from, to) = (0, 0);
        foreach (var (oldIndex, newIndex) in matches.Append((old.Count, updated.Count)))
        {
            // Aynı sayıda satır değiştiyse bunlar düzeltmedir; sıra ile eşlenir.
            var keepsTimes = oldIndex - from == newIndex - to;
            for (var i = to; i < newIndex; i++)
            {
                result.Add(new LyricsLine(keepsTimes ? old[from + i - to].Start : null, updated[i]));
            }

            if (newIndex < updated.Count)
            {
                result.Add(old[oldIndex]);
            }

            (from, to) = (oldIndex + 1, newIndex + 1);
        }

        Change(result);
    }

    public void Undo() => Move(_undo, _redo);

    public void Redo() => Move(_redo, _undo);

    private void ReplaceLine(int index, LyricsLine line) =>
        Change([.. Current.Lines.Select((old, i) => i == index ? line : old)]);

    private void Change(IReadOnlyList<LyricsLine> lines) => Change(Current with { Lines = lines });

    private void Change(LyricsText changed)
    {
        if (changed.Equals(Current))
        {
            return;
        }

        _redo.Clear();
        _undo.Add(Current);
        if (_undo.Count > HistoryLimit)
        {
            _undo.RemoveAt(0);
        }

        Current = changed;
    }

    private void Move(List<LyricsText> from, List<LyricsText> to)
    {
        if (from.Count == 0)
        {
            return;
        }

        to.Add(Current);
        Current = from[^1];
        from.RemoveAt(from.Count - 1);
    }

    private static List<(int Old, int New)> LongestCommonLines(List<string> old, List<string> updated)
    {
        var lengths = new int[old.Count + 1, updated.Count + 1];
        for (var i = old.Count - 1; i >= 0; i--)
        {
            for (var j = updated.Count - 1; j >= 0; j--)
            {
                lengths[i, j] = old[i] == updated[j] ? lengths[i + 1, j + 1] + 1 : Math.Max(lengths[i + 1, j], lengths[i, j + 1]);
            }
        }

        var matches = new List<(int, int)>();
        for (var (i, j) = (0, 0); i < old.Count && j < updated.Count;)
        {
            if (old[i] == updated[j])
            {
                matches.Add((i++, j++));
            }
            else if (lengths[i + 1, j] >= lengths[i, j + 1])
            {
                i++;
            }
            else
            {
                j++;
            }
        }

        return matches;
    }
}
