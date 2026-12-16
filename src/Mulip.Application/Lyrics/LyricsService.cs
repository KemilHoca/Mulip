using System.Text;
using System.Text.Json;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;

namespace Mulip.Application.Lyrics;

/// <summary>Söz sürümünün düzenlenebilen bilgileri.</summary>
public sealed record LyricsDraft(string Name, string Language, string Description, LyricsText Text);

/// <summary>Söz metinlerini kendi dosyalarında saklar; TXT ve LRC okur, yazar.</summary>
public sealed class LyricsService(IWorkspace workspace, LibraryService library, IMediaReader media)
{
    /// <summary>Daha büyük dosya söz değildir; yanlış seçilen dosya belleği doldurmasın.</summary>
    private const int MaxBytes = 2 * 1024 * 1024;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <returns>Metin; dosya eksik veya bozuksa <c>null</c>.</returns>
    public Task<LyricsText?> ReadAsync(LyricsVersion version) => Task.Run(() => Read(workspace.Lyrics, version.TextId));

    /// <summary>Yeni sürüm ekler veya var olanı günceller. Her kayıt yeni dosya yazar; eskisi geri alma için durur.</summary>
    public async Task<LibraryResult> SaveAsync(Guid songId, Guid? versionId, LyricsDraft draft)
    {
        var textId = Guid.NewGuid();
        try
        {
            await Task.Run(() => Write(workspace.Lyrics, textId, draft.Text));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new LibraryResult(LibraryError.SaveFailed);
        }

        var result = await library.SaveLyricsAsync(songId, versionId, draft, textId);
        if (!result.Succeeded)
        {
            workspace.Lyrics.Delete(textId);
        }

        return result;
    }

    /// <summary>TXT veya LRC okur; müzik dosyası seçilirse içine gömülü sözü alır.</summary>
    /// <returns>Dosyada söz yoksa veya okunamıyorsa <c>null</c>.</returns>
    public Task<LyricsText?> ImportAsync(string path) => Task.Run(() =>
    {
        try
        {
            if (!IsTextFile(path))
            {
                return media.ReadLyrics(path);
            }

            if (new FileInfo(path).Length > MaxBytes)
            {
                return null;
            }

            var text = LrcFormat.Parse(Decode(File.ReadAllBytes(path)));
            return text.IsEmpty ? null : text;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    });

    /// <summary>Uzantı .lrc ise zamanlarıyla, değilse düz metin olarak yazar.</summary>
    public Task<bool> ExportAsync(LyricsText text, string path) => Task.Run(() =>
    {
        try
        {
            var isLrc = Path.GetExtension(path).Equals(".lrc", StringComparison.OrdinalIgnoreCase);
            var content = isLrc ? LrcFormat.Write(text) : text.ToPlainText().ReplaceLineEndings();
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    });

    public static void Write(IFileStore store, Guid id, LyricsText text) => store.Save(id, JsonSerializer.SerializeToUtf8Bytes(
        new Document(1, text.Tags, [.. text.Lines.Select(line => new Line(line.Start?.TotalMilliseconds, line.Text))]), Json));

    public static LyricsText? Read(IFileStore store, Guid id)
    {
        try
        {
            using var stream = store.Open(id);
            return JsonSerializer.Deserialize<Document>(stream, Json) is { Version: 1, Lines: not null, Tags: not null } document
                && document.Lines.All(line => line?.Text is not null)
                    ? new([.. document.Lines.Select(line => new LyricsLine(
                        line.Ms is { } ms ? TimeSpan.FromMilliseconds(ms) : null, line.Text))], document.Tags)
                    : null;
        }
        catch (Exception exception) when (exception
            is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or OverflowException)
        {
            return null;
        }
    }

    /// <summary>Önce UTF-8 denenir; olmuyorsa eski Türkçe Windows kodlaması kabul edilir.</summary>
    public static string Decode(byte[] content)
    {
        if (content.AsSpan().StartsWith(Encoding.Unicode.Preamble) || content.AsSpan().StartsWith(Encoding.BigEndianUnicode.Preamble))
        {
            using var reader = new StreamReader(new MemoryStream(content), detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }

        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(content).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(1254)!.GetString(content);
        }
    }

    private static bool IsTextFile(string path) => Path.GetExtension(path).ToLowerInvariant() is ".lrc" or ".txt" or "";

    private sealed record Document(int Version, IReadOnlyList<string> Tags, IReadOnlyList<Line> Lines);

    private sealed record Line(double? Ms, string Text);
}
