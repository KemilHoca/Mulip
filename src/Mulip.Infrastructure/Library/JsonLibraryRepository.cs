using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Library;

/// <summary>Kütüphaneyi tek JSON dosyasında tutar; böylece birden çok kaydı değiştiren işlem bölünmeden yazılır.</summary>
public sealed class JsonLibraryRepository(MulipDataPaths paths) : ILibraryRepository
{
    private const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        // Türkçe harfler dosyada okunur kalsın.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false), new SongDurationConverter() },
    };

    /// <summary>Son okunan veya yazılan sağlam içerik; dışarıdan değişikliği fark etmek ve önceki sürümü saklamak için.</summary>
    private byte[]? _lastKnownContent;

    public async Task<LibraryLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        _lastKnownContent = null;
        try
        {
            var content = await ReadIfExistsAsync(paths.DemoLibraryFile, cancellationToken).ConfigureAwait(false);
            if (content is null)
            {
                return new(LibraryLoadStatus.NotFound, LibraryData.Empty);
            }

            var result = Parse(content);
            if (result.Status == LibraryLoadStatus.Loaded)
            {
                _lastKnownContent = content;
            }

            return result;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new(LibraryLoadStatus.Unavailable, LibraryData.Empty);
        }
    }

    public async Task SaveAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        // Dosya dışarıdan silindiyse yeniden oluşturulur; dışarıdan değiştirildiyse üzerine yazılmaz.
        var onDisk = await ReadIfExistsAsync(paths.DemoLibraryFile, cancellationToken).ConfigureAwait(false);
        if (onDisk is not null && (_lastKnownContent is null || !onDisk.AsSpan().SequenceEqual(_lastKnownContent)))
        {
            throw new LibraryChangedOutsideException();
        }

        if (_lastKnownContent is not null)
        {
            await AtomicFileWriter.WriteAsync(paths.DemoPreviousLibraryFile, _lastKnownContent, cancellationToken)
                .ConfigureAwait(false);
        }

        await WriteAsync(data, cancellationToken).ConfigureAwait(false);
    }

    public async Task<LibraryData?> LoadPreviousAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await ReadIfExistsAsync(paths.DemoPreviousLibraryFile, cancellationToken).ConfigureAwait(false);
            return content is not null && Parse(content) is { Status: LibraryLoadStatus.Loaded } result ? result.Data : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public async Task ReplaceCorruptAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        // Kopya alınamazsa hata oluşur ve bozuk dosyaya dokunulmaz.
        if (File.Exists(paths.DemoLibraryFile))
        {
            var copyName = $"library.corrupt-{DateTime.UtcNow:yyyyMMdd'T'HHmmssfff'Z'}.json";
            File.Copy(paths.DemoLibraryFile, Path.Combine(paths.DemoDirectory, copyName));
        }

        await WriteAsync(data, cancellationToken).ConfigureAwait(false);
    }

    private static LibraryLoadResult Parse(byte[] content)
    {
        try
        {
            // Sürüm önce tek başına okunur: yeni sürümün bilinmeyen alanları dosyayı "bozuk" göstermemelidir.
            var version = JsonSerializer.Deserialize<VersionHeader>(content, Options)?.SchemaVersion;
            if (version > CurrentSchemaVersion)
            {
                return new(LibraryLoadStatus.NewerVersion, LibraryData.Empty);
            }

            if (version == CurrentSchemaVersion
                && JsonSerializer.Deserialize<LibraryDocument>(content, Options)?.ToData() is { } data
                && data.IsConsistent())
            {
                return new(LibraryLoadStatus.Loaded, data);
            }
        }
        catch (JsonException)
        {
            // Aşağıda bozuk olarak bildirilir.
        }

        return new(LibraryLoadStatus.Corrupt, LibraryData.Empty);
    }

    private static async Task<byte[]?> ReadIfExistsAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private async Task WriteAsync(LibraryData data, CancellationToken cancellationToken)
    {
        var content = JsonSerializer.SerializeToUtf8Bytes(LibraryDocument.From(data), Options);
        await AtomicFileWriter.WriteAsync(paths.DemoLibraryFile, content, cancellationToken).ConfigureAwait(false);
        _lastKnownContent = content;
    }

    private sealed record VersionHeader(int SchemaVersion);

    private sealed record LibraryDocument
    {
        public required int SchemaVersion { get; init; }

        public required IReadOnlyList<Song> Songs { get; init; }

        public required IReadOnlyList<Artist> Artists { get; init; }

        public required IReadOnlyList<SongArtistRelation> SongArtists { get; init; }

        public required IReadOnlyList<TrashedSong> Trash { get; init; }

        public required IReadOnlyList<Tombstone> Tombstones { get; init; }

        public static LibraryDocument From(LibraryData data) => new()
        {
            SchemaVersion = CurrentSchemaVersion,
            Songs = data.Songs,
            Artists = data.Artists,
            SongArtists = data.SongArtists,
            Trash = data.Trash,
            Tombstones = data.Tombstones,
        };

        // JSON listelerinin içindeki null kayıtlar C# tarafından engellenmez; dosya bozuk sayılır.
        public LibraryData? ToData() =>
            Songs.Contains(null!) || Artists.Contains(null!) || SongArtists.Contains(null!)
            || Trash.Contains(null!) || Trash.Any(item => item.Artists.Contains(null!)) || Tombstones.Contains(null!)
                ? null
                : new LibraryData
                {
                    Songs = Songs,
                    Artists = Artists,
                    SongArtists = SongArtists,
                    Trash = Trash,
                    Tombstones = Tombstones,
                };
    }

    private sealed class SongDurationConverter : JsonConverter<SongDuration>
    {
        public override SongDuration Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.String && SongDuration.TryParse(reader.GetString(), out var duration)
                ? duration
                : throw new JsonException("Geçersiz şarkı süresi.");

        public override void Write(Utf8JsonWriter writer, SongDuration value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}
