using System.Text;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace Mulip.Desktop.Services;

/// <summary>İşletim sisteminin klasör ve dosya seçme pencereleri.</summary>
public interface IFilePicker
{
    /// <returns>Seçilen klasör; vazgeçildiyse <c>null</c>.</returns>
    Task<string?> PickFolderAsync(string title);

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
