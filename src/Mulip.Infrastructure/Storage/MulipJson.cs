using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mulip.Core.Library;

namespace Mulip.Infrastructure.Storage;

/// <summary>Bütün veri dosyalarının ortak JSON kuralları.</summary>
internal static class MulipJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        // Türkçe harfler dosyada okunur kalsın.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false), new SongDurationConverter() },
    };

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
