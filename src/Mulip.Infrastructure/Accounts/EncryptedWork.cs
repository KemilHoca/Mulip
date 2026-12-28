using System.Collections.Concurrent;
using Mulip.Application.Import;
using Mulip.Application.Storage;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Accounts;

/// <summary>Hesabın geçici medya dosyaları: <c>Operations/work/{ad}.enc</c>. Adın sonu kasanın artık dosyalarınınkine benzemez.</summary>
internal sealed class EncryptedWorkFolder(string accountFolder, MediaGate gate)
{
    private readonly string _folder = Path.Combine(accountFolder, "Operations", "work");
    private readonly ConcurrentDictionary<string, byte> _inUse = new();

    public long AvailableBytes => DiskSpace.Of(accountFolder).Available ?? long.MaxValue;

    /// <exception cref="IOException">Hesap klasörü yok veya hesap kilitli.</exception>
    public IMediaWork Create(string extension)
    {
        if (!Directory.Exists(accountFolder))
        {
            throw new IOException("Hesap klasörü bulunamadı.");
        }

        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, $"{Guid.NewGuid():N}.enc");
        _inUse.TryAdd(path, 0);
        try
        {
            return new EncryptedWork(path, extension, gate, () => _inUse.TryRemove(path, out _));
        }
        catch
        {
            _inUse.TryRemove(path, out _);
            throw;
        }
    }

    /// <summary>Önceki çalışmadan kalanları siler. Anahtarları kapanışta yok olduğu için onları zaten kimse açamaz.</summary>
    public void Clear()
    {
        if (!Directory.Exists(_folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(_folder, "*.enc").Where(file => !_inUse.ContainsKey(file)))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out _))
            {
                continue;
            }

            try
            {
                File.Delete(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Sonraki açılışta yeniden denenir.
            }
        }
    }
}

/// <summary>
/// Dönüştürülürken yazılan içerik. Kendine ait, diske hiç yazılmayan bir anahtarla şifrelenir; uygulama çökerse geride kalan dosya
/// açılamaz. Kalıcı dosya, hesabın anahtarıyla ayrıca yazılır.
/// </summary>
internal sealed class EncryptedWork : IMediaWork
{
    private readonly string _path;
    private readonly MediaGate _gate;
    private readonly Action _closed;
    private readonly MasterKey _key = MasterKey.Generate();
    private readonly Guid _id = Guid.NewGuid();
    private readonly List<(long Offset, byte[] Bytes)> _patches = [];

    public EncryptedWork(string path, string extension, MediaGate gate, Action closed)
    {
        (_path, _gate, _closed) = (path, gate, closed);
        Content = MediaInput.Decrypted(extension, Open);
        try
        {
            gate.Add(_key);
        }
        catch
        {
            _key.Dispose();
            throw;
        }
    }

    public MediaInput Content { get; }

    public void Write(Stream source) => _gate.Run(() =>
    {
        _patches.Clear();
        using var target = new FileStream(_path, FileMode.Create, FileAccess.Write, FileShare.None, 1);
        using var watched = new WatchedStream(source, _gate, CancellationToken.None, ownsInner: false);
        EncryptedMedia.Encrypt(_key, _id, _id, watched, target, EncryptedMediaKind.Work);
        return true;
    });

    /// <summary>Şifreli dosya yerinde değiştirilemez; değişiklik bellekte tutulur ve okunurken uygulanır.</summary>
    public void Patch(long offset, byte[] bytes) => _patches.Add((offset, bytes));

    public async ValueTask DisposeAsync()
    {
        _gate.Remove(_key);
        _key.Dispose();
        await WorkFile.DeleteAsync(_path, "media").ConfigureAwait(false);
        _closed();
    }

    private Stream Open() => _gate.Open(() =>
    {
        var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1);
        try
        {
            var content = EncryptedMedia.OpenRead(_key, _id, _id, file, EncryptedMediaKind.Work);
            return _patches.Count == 0 ? content : new PatchedStream(content, [.. _patches]);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    });
}

/// <summary>Kaynağı, küçük bölümleri değiştirilmiş olarak okur.</summary>
internal sealed class PatchedStream(Stream inner, IReadOnlyList<(long Offset, byte[] Bytes)> patches) : Stream
{
    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => inner.Length;

    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    public override int Read(Span<byte> buffer)
    {
        var start = inner.Position;
        var read = inner.Read(buffer);
        foreach (var (offset, bytes) in patches)
        {
            var from = Math.Max(offset, start);
            var to = Math.Min(offset + bytes.Length, start + read);
            if (from < to)
            {
                bytes.AsSpan((int)(from - offset), (int)(to - from)).CopyTo(buffer[(int)(from - start)..]);
            }
        }

        return read;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
