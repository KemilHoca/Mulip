using System.Text;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Mulip.Application.Import;

namespace Mulip.Desktop.Services;

/// <summary>İşletim sisteminin klasör ve dosya seçme pencereleri.</summary>
public interface IFilePicker
{
    /// <returns>Seçilen klasör; vazgeçildiyse <c>null</c>.</returns>
    Task<string?> PickFolderAsync(string title);

    /// <returns>Seçilen ses dosyaları; vazgeçildiyse boş liste.</returns>
    /// <param name="videos">Yalnız sesi alınacak video uzantıları.</param>
    Task<IReadOnlyList<string>> PickAudioAsync(string title, IReadOnlyCollection<string> extensions, IReadOnlyCollection<string> videos);

    Task<string?> PickImageAsync(string title);

    /// <returns>TXT, LRC veya içinde söz olabilecek müzik dosyası.</returns>
    Task<string?> PickLyricsAsync(string title);

    Task<IReadOnlyList<string>> PickVideosAsync(string title, bool allowsMany);

    /// <returns>Dışa aktarılacak dosyanın yolu (.lrc veya .txt); vazgeçildiyse <c>null</c>.</returns>
    Task<string?> PickLyricsTargetAsync(string title, string suggestedName, bool prefersLrc);

    /// <returns>Seçilen <c>.mylibrary</c> veya <c>.mylibrary-open</c> dosyası; vazgeçildiyse <c>null</c>.</returns>
    Task<string?> PickBackupAsync(string title);

    /// <returns>Oluşturulacak dosyanın yolu; vazgeçildiyse <c>null</c>. Dosya henüz yazılmaz.</returns>
    Task<string?> PickTargetAsync(string title, string suggestedName, string extension);

    /// <returns>Vazgeçildiyse <c>null</c>, kaydedilemediyse <c>false</c>.</returns>
    Task<bool?> SaveTextAsync(string title, string suggestedName, string content);

    /// <param name="create">İçerik ancak yer seçildikten sonra hazırlanır.</param>
    /// <returns>Vazgeçildiyse <c>null</c>, kaydedilemediyse <c>false</c>.</returns>
    Task<bool?> SaveFileAsync(string title, string suggestedName, string extension, Func<Task<byte[]>> create);
}

public sealed class FilePicker : IFilePicker
{
    private static IStorageProvider? Storage =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow?.StorageProvider;

    private const string VideoNames = "MP4, MOV, MKV, AVI, WebM, WMV, MPEG, FLV, 3GP";

    public async Task<string?> PickLyricsAsync(string title) => (await PickAsync(title, allowsMany: false,
        new FilePickerFileType("LRC, TXT") { Patterns = ["*.lrc", "*.txt"] },
        new FilePickerFileType("MP3, FLAC, M4A, OGG, WMA") { Patterns = ["*.mp3", "*.flac", "*.m4a", "*.ogg", "*.wma"] })).FirstOrDefault();

    public Task<IReadOnlyList<string>> PickVideosAsync(string title, bool allowsMany) =>
        PickAsync(title, allowsMany, new FilePickerFileType(VideoNames) { Patterns = [.. ImportScanner.VideoExtensions.Select(extension => $"*{extension}")] });

    public async Task<string?> PickLyricsTargetAsync(string title, string suggestedName, bool prefersLrc)
    {
        if (Storage is not { } storage)
        {
            return null;
        }

        FilePickerFileType lrc = new("LRC") { Patterns = ["*.lrc"] };
        FilePickerFileType txt = new("TXT") { Patterns = ["*.txt"] };
        using var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = prefersLrc ? "lrc" : "txt",
            FileTypeChoices = prefersLrc ? [lrc, txt] : [txt, lrc],
        });
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickBackupAsync(string title) =>
        (await PickAsync(title, allowsMany: false, new FilePickerFileType("Mulip (.mylibrary, .mylibrary-open)")
        {
            Patterns = ["*.mylibrary", "*.mylibrary-open"],
        })).FirstOrDefault();

    public async Task<string?> PickTargetAsync(string title, string suggestedName, string extension)
    {
        if (Storage is not { } storage)
        {
            return null;
        }

        using var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = extension,
            FileTypeChoices = [new FilePickerFileType(extension.StartsWith("mylibrary", StringComparison.Ordinal) ? $"Mulip (.{extension})" : extension.ToUpperInvariant()) { Patterns = [$"*.{extension}"] }],
        });
        return file?.TryGetLocalPath();
    }

    private static async Task<IReadOnlyList<string>> PickAsync(string title, bool allowsMany, params FilePickerFileType[] types)
    {
        if (Storage is not { } storage)
        {
            return [];
        }

        var files = await storage.OpenFilePickerAsync(
            new FilePickerOpenOptions { Title = title, AllowMultiple = allowsMany, FileTypeFilter = types });
        return [.. files.Select(file => file.TryGetLocalPath()).OfType<string>()];
    }

    public async Task<string?> PickFolderAsync(string title)
    {
        if (Storage is not { } storage)
        {
            return null;
        }

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });
        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

    public Task<IReadOnlyList<string>> PickAudioAsync(string title, IReadOnlyCollection<string> extensions, IReadOnlyCollection<string> videos)
    {
        const string Music = "MP3, WAV, FLAC, M4A, OGG, WMA";
        string[] musicPatterns = [.. extensions.Select(extension => $"*{extension}")];
        string[] videoPatterns = [.. videos.Select(extension => $"*{extension}")];
        return PickAsync(title, allowsMany: true,
            new FilePickerFileType($"{Music}, {VideoNames}") { Patterns = [.. musicPatterns, .. videoPatterns] },
            new FilePickerFileType(Music) { Patterns = musicPatterns },
            new FilePickerFileType(VideoNames) { Patterns = videoPatterns });
    }

    public async Task<string?> PickImageAsync(string title)
    {
        if (Storage is not { } storage)
        {
            return null;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            FileTypeFilter = [FilePickerFileTypes.ImageAll],
        });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public Task<bool?> SaveTextAsync(string title, string suggestedName, string content) =>
        SaveFileAsync(title, suggestedName, "txt", () => Task.FromResult(Encoding.UTF8.GetBytes(content)));

    public async Task<bool?> SaveFileAsync(string title, string suggestedName, string extension, Func<Task<byte[]>> create)
    {
        if (Storage is not { } storage)
        {
            return false;
        }

        using var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = extension,
            FileTypeChoices = [new FilePickerFileType(extension.ToUpperInvariant()) { Patterns = [$"*.{extension}"] }],
        });
        if (file is null)
        {
            return null;
        }

        try
        {
            var content = await create();
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(content);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
