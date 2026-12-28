using System.Security.Cryptography;
using Mulip.Application.Import;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Hesabın müzik, video veya Canvas klasörü: <c>{UUID}{uzantı}.enc</c>. Dosyalar parça parça şifrelenir ve çözülür; çözülmüş içerik
/// diske yazılmaz.
/// </summary>
/// <param name="folder">Hesabın veya birleştirme hazırlığının klasörü.</param>
/// <param name="extensions">Bir kimliğin yalnız tek uzantılı dosyası bulunur.</param>
internal sealed class EncryptedMediaFolder(
    string folder, string directoryName, IReadOnlyList<string> extensions, EncryptedMediaKind kind, Guid accountId, MasterKey key, MediaGate gate)
{
    private const string EncryptedExtension = ".enc";

    private string Folder => Path.Combine(folder, directoryName);

    /// <returns>Dosya yoksa <c>null</c>.</returns>
    public MediaInput? Find(Guid id) => ExtensionOf(id) is { } extension ? MediaInput.Decrypted(extension, () => Open(id)) : null;

    /// <returns>Dosyanın uzantısı (ör. <c>.flac</c>); dosya yoksa <c>null</c>.</returns>
    public string? ExtensionOf(Guid id) => extensions.FirstOrDefault(extension => File.Exists(PathOf(id, extension)));

    /// <summary>İleri sarılabilir çözülmüş akış.</summary>
    /// <exception cref="IOException">Dosya yok, bozuk veya hesap kilitli.</exception>
    public Stream Open(Guid id) => gate.Open(() => Decrypt(ExistingPathOf(id), id));

    /// <summary>
    /// İçeriği yeni bir dosya anahtarıyla şifreler, diskten geri okuyup karşılaştırır ve ancak ondan sonra yerine koyar.
    /// </summary>
    /// <param name="open">Çözülmüş kaynağı açar.</param>
    /// <exception cref="IOException">Yazılamadı, doğrulanamadı veya hesap kilitli; eski dosya yerindedir.</exception>
    public void Save(Guid id, string extension, Func<Stream> open, CancellationToken cancellationToken = default)
    {
        if (!extensions.Contains(extension))
        {
            throw new ArgumentException("Bu klasörde bu biçim saklanmaz.", nameof(extension));
        }

        // Disk çıkarılmışsa klasör yeniden oluşturulmaz; dosya yanlış yere yazılmaz.
        if (!Directory.Exists(folder))
        {
            throw new IOException("Hesap klasörü bulunamadı.");
        }

        gate.Run(() =>
        {
            Directory.CreateDirectory(Folder);
            var target = PathOf(id, extension);
            var temporary = $"{target}.{Guid.NewGuid():N}.tmp";
            try
            {
                byte[] expected;
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1))
                using (var source = new WatchedStream(open(), gate, cancellationToken))
                {
                    EncryptedMedia.Encrypt(key, accountId, id, source, file, kind);
                    file.Flush(flushToDisk: true);
                    expected = source.Hash();
                }

                using (var written = new WatchedStream(Decrypt(temporary, id), gate, cancellationToken))
                {
                    written.ReadToEnd();
                    if (!written.Hash().AsSpan().SequenceEqual(expected))
                    {
                        throw new IOException("Şifrelenen dosya doğrulanamadı.");
                    }
                }

                File.Move(temporary, target, overwrite: true);
            }
            finally
            {
                File.Delete(temporary);
            }

            DeleteOthers(id, extension);
            return true;
        });
    }

    /// <summary>Dosyanın bütün parçalarını çözerek doğrular.</summary>
    /// <param name="step">Her parçadan sonra çağrılır; uzun denetim burada yavaşlatılır.</param>
    /// <returns>Çözülmüş boy.</returns>
    /// <exception cref="InvalidDataException">Dosya bozuk veya bu hesaba ait değil.</exception>
    /// <exception cref="IOException">Dosya okunamadı veya hesap kilitli.</exception>
    public long Verify(Guid id, CancellationToken cancellationToken = default, Action? step = null) => gate.Run(() =>
    {
        try
        {
            using var stream = new WatchedStream(Decrypt(ExistingPathOf(id), id), gate, cancellationToken);
            return stream.ReadToEnd(step);
        }
        catch (Exception exception) when (exception is CryptographicException or NewerFormatException)
        {
            throw new InvalidDataException("Dosya bozuk veya bu hesaba ait değil.", exception);
        }
    });

    /// <summary>Diskteki şifreli dosya, olduğu gibi.</summary>
    /// <exception cref="IOException">Dosya yok veya okunamıyor.</exception>
    public Stream OpenEncrypted(Guid id) => OpenFile(ExistingPathOf(id));

    public long SizeOf(Guid id) => ExtensionOf(id) is { } extension ? new FileInfo(PathOf(id, extension)).Length : 0;

    /// <summary>Aynı hesabın hazırlık klasöründe doğrulanmış dosyasını bu klasöre alır.</summary>
    public void TakeFrom(EncryptedMediaFolder staging, Guid id)
    {
        Directory.CreateDirectory(Folder);
        var extension = staging.ExtensionOf(id) ?? throw new FileNotFoundException("Hazırlanan medya dosyası yok.");
        File.Move(staging.PathOf(id, extension), PathOf(id, extension), overwrite: false);
    }

    /// <returns>Dosya artık yoksa <c>true</c>. Biri silinemese de ötekiler denenir.</returns>
    public bool Delete(Guid id) => extensions.Count(extension => !TryDelete(PathOf(id, extension))) == 0;

    /// <summary>Adı kimlik olmayan dosyalar yok sayılır.</summary>
    public IReadOnlyList<Guid> List() => [.. extensions.SelectMany(extension => new ManagedFolder(Folder, extension + EncryptedExtension).List()).Distinct()];

    private Stream Decrypt(string path, Guid id)
    {
        var file = OpenFile(path);
        try
        {
            return EncryptedMedia.OpenRead(key, accountId, id, file, kind);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    // Paylaşım izni sayesinde çalan dosya da kalıcı olarak silinebilir. Okuma zaten büyük parçalarla yapılır.
    private static FileStream OpenFile(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1);

    private void DeleteOthers(Guid id, string kept)
    {
        foreach (var extension in extensions.Where(extension => extension != kept))
        {
            TryDelete(PathOf(id, extension));
        }
    }

    private static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private string ExistingPathOf(Guid id) =>
        PathOf(id, ExtensionOf(id) ?? throw new FileNotFoundException("Şifreli medya dosyası bulunamadı."));

    private string PathOf(Guid id, string extension) => Path.Combine(Folder, $"{id:D}{extension}{EncryptedExtension}");
}

/// <summary>Okunan içeriğin özetini çıkarır; iptal edilince veya hesap kilitlenince okumayı bırakır.</summary>
/// <param name="ownsInner">Kapanınca kaynağı da kapatır.</param>
internal sealed class WatchedStream(Stream inner, MediaGate gate, CancellationToken cancellationToken, bool ownsInner = true) : ForwardStream
{
    private const int BufferSize = 1 << 20;

    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    public override int Read(Span<byte> buffer)
    {
        cancellationToken.ThrowIfCancellationRequested();
        gate.ThrowIfClosed();
        var read = inner.Read(buffer);
        _hash.AppendData(buffer[..read]);
        return read;
    }

    public byte[] Hash() => _hash.GetHashAndReset();

    public long ReadToEnd(Action? step = null)
    {
        var buffer = new byte[BufferSize];
        var total = 0L;
        try
        {
            while (Read(buffer) is var read and > 0)
            {
                total += read;
                step?.Invoke();
            }

            return total;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hash.Dispose();
            if (ownsInner)
            {
                inner.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}
