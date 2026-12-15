using System.Text.Json;
using System.Text.Json.Serialization;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Preferences;

public sealed class JsonPreferencesStore(MulipDataPaths paths) : IPreferencesStore
{
    private const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public async Task<PreferencesLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        var path = paths.DemoSettingsFile;
        try
        {
            var json = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            var document = JsonSerializer.Deserialize<PreferencesDocument>(json, Options);

            if (document?.Preferences is null || document.SchemaVersion < 1)
            {
                return PreserveCorruptFile(path);
            }

            return document.SchemaVersion > CurrentSchemaVersion
                ? new(AppPreferences.Default, PreferencesLoadStatus.Unavailable)
                : new(document.Preferences, PreferencesLoadStatus.Loaded);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(AppPreferences.Default, PreferencesLoadStatus.NotFound);
        }
        catch (JsonException)
        {
            return PreserveCorruptFile(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new(AppPreferences.Default, PreferencesLoadStatus.Unavailable);
        }
    }

    public Task SaveAsync(AppPreferences preferences, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new PreferencesDocument(CurrentSchemaVersion, preferences), Options);
        return AtomicFileWriter.WriteAsync(paths.DemoSettingsFile, json, cancellationToken);
    }

    /// <summary>Bozuk dosyanın kopyasını alır. Kopya alınamazsa dosyanın üzerine yazılmasına izin verilmez.</summary>
    private static PreferencesLoadResult PreserveCorruptFile(string path)
    {
        try
        {
            var copyName = $"settings.corrupt-{DateTime.UtcNow:yyyyMMdd'T'HHmmssfff'Z'}.json";
            File.Copy(path, Path.Combine(Path.GetDirectoryName(path)!, copyName));
            return new(AppPreferences.Default, PreferencesLoadStatus.CorruptFilePreserved);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new(AppPreferences.Default, PreferencesLoadStatus.Unavailable);
        }
    }

    private sealed record PreferencesDocument(int SchemaVersion, AppPreferences? Preferences);
}
