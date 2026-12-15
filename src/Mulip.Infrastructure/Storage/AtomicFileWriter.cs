namespace Mulip.Infrastructure.Storage;

/// <summary>
/// Dosyayı güvenli biçimde değiştirir: geçici dosyaya yaz, diske aktar, geri okuyup doğrula, sonra yer değiştir.
/// Herhangi bir adım başarısız olursa önceki geçerli dosya olduğu gibi kalır.
/// </summary>
public static class AtomicFileWriter
{
    public static async Task WriteAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);

        // Yer değiştirmenin tek adımda yapılabilmesi için geçici dosya aynı klasörde olmalıdır.
        var temporaryPath = Path.Combine(directory, $"{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
            {
                await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            var written = await File.ReadAllBytesAsync(temporaryPath, cancellationToken).ConfigureAwait(false);
            if (!content.Span.SequenceEqual(written))
            {
                throw new IOException($"Yazılan dosya doğrulanamadı: {path}");
            }

            File.Move(temporaryPath, path, overwrite: true);
        }
        catch
        {
            TryDeleteTemporaryFile(temporaryPath);
            throw;
        }
    }

    private static void TryDeleteTemporaryFile(string temporaryPath)
    {
        try
        {
            File.Delete(temporaryPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Asıl yazma hatası çağırana iletilir; artık geçici dosya veri kaybına yol açmaz.
        }
    }
}
