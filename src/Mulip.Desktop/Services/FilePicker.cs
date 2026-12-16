using System.Text;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace Mulip.Desktop.Services;

/// <summary>İşletim sisteminin klasör ve dosya seçme pencereleri.</summary>
public interface IFilePicker
{
    /// <returns>Seçilen klasör; vazgeçildiyse <c>null</c>.</returns>
    Task<string?> PickFolderAsync(string title);

    /// <returns>Seçilen ses dosyaları; vazgeçildiyse boş liste.</returns>
    Task<IReadOnlyList<string>> PickAudioAsync(string title, IReadOnlyCollection<string> extensions);

    Task<string?> PickImageAsync(string title);

    /// <returns>Vazgeçildiyse <c>null</c>, kaydedilemediyse <c>false</c>.</returns>
    Task<bool?> SaveTextAsync(string title, string suggestedName, string content);
}

public sealed class FilePicker : IFilePicker
{
    private static IStorageProvider? Storage =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow?.StorageProvider;

    public async Task<string?> PickFolderAsync(string title)
    {
        if (Storage is not { } storage)
        {
            return null;
        }

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });
        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

    public async Task<IReadOnlyList<string>> PickAudioAsync(string title, IReadOnlyCollection<string> extensions)
    {
        if (Storage is not { } storage)
        {
            return [];
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType("MP3, WAV, FLAC, M4A, OGG, WMA")
                {
                    Patterns = [.. extensions.Select(extension => $"*{extension}")],
                },
            ],
        });
        return [.. files.Select(file => file.TryGetLocalPath()).OfType<string>()];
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

    public async Task<bool?> SaveTextAsync(string title, string suggestedName, string content)
    {
        if (Storage is not { } storage)
        {
            return false;
        }

        using var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = "txt",
        });
        if (file is null)
        {
            return null;
        }

        try
        {
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(Encoding.UTF8.GetBytes(content));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
