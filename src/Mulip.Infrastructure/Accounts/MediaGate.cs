using System.Security.Cryptography;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Hesabın çözülmüş medya akışlarını izler. Hesap kilitlenince hepsi kapanır, bellekteki çözülmüş parçalar silinir ve yenisi
/// açılmaz; ana anahtar ancak bundan sonra silinebilir.
/// </summary>
internal sealed class MediaGate
{
    private readonly Lock _lock = new();
    private readonly HashSet<IDisposable> _open = [];
    private readonly ManualResetEventSlim _idle = new(initialState: true);
    private int _running;
    private bool _isClosed;

    /// <summary>Anahtarı kullanan bir iş. Süren iş bitmeden <see cref="Close"/> dönmez.</summary>
    /// <exception cref="IOException">Hesap kilitli.</exception>
    public T Run<T>(Func<T> action)
    {
        lock (_lock)
        {
            ThrowIfClosed();
            _running++;
            _idle.Reset();
        }

        try
        {
            return action();
        }
        catch (Exception exception) when (exception is CryptographicException or NewerFormatException)
        {
            throw new IOException("Şifreli dosya açılamadı.", exception);
        }
        finally
        {
            lock (_lock)
            {
                if (--_running == 0)
                {
                    _idle.Set();
                }
            }
        }
    }

    /// <summary>Çözülmüş bir akış açar; hesap kilitlenince okuması durur.</summary>
    /// <exception cref="IOException">Dosya yok, bozuk veya hesap kilitli.</exception>
    public Stream Open(Func<Stream> open) => Run(() =>
    {
        var stream = new LockableStream(open(), Remove);
        try
        {
            Add(stream);
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    });

    /// <summary>Hesapla birlikte kapanacak bir kaynağı (ör. geçici dosyanın anahtarını) ekler.</summary>
    /// <exception cref="IOException">Hesap kilitli.</exception>
    public void Add(IDisposable resource)
    {
        lock (_lock)
        {
            ThrowIfClosed();
            _open.Add(resource);
        }
    }

    public void Remove(IDisposable resource)
    {
        lock (_lock)
        {
            _open.Remove(resource);
        }
    }

    /// <exception cref="IOException">Hesap kilitli.</exception>
    public void ThrowIfClosed()
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                throw new IOException("Hesap kilitli.");
            }
        }
    }

    public void Close()
    {
        lock (_lock)
        {
            _isClosed = true;
        }

        // Akışlar önce kapanır: onları okuyan işler hata alıp biter. Kapanırken eklenen olamaz.
        DisposeAll(resource => resource is Stream);
        _idle.Wait();
        DisposeAll(_ => true);
    }

    private void DisposeAll(Func<IDisposable, bool> isIncluded)
    {
        List<IDisposable> resources;
        lock (_lock)
        {
            resources = [.. _open.Where(isIncluded)];
        }

        // Kilit bırakılmıştır: kapanan akış kendini listeden çıkarır ve süren okumasını bekler.
        foreach (var resource in resources)
        {
            resource.Dispose();
        }
    }
}

/// <summary>
/// Başka bir iş parçacığından kapatılabilen akış. Süren okuma biter, sonrakiler hata verir. Bozuk şifreli veri, çağıranların zaten
/// karşıladığı okuma hatasına çevrilir.
/// </summary>
internal sealed class LockableStream(Stream inner, Action<IDisposable> closed) : Stream
{
    private readonly Lock _lock = new();
    private bool _isDisposed;

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length { get; } = inner.Length;

    public override long Position
    {
        get => Use(() => inner.Position);
        set => Use(() => inner.Position = value);
    }

    public override int Read(Span<byte> buffer)
    {
        lock (_lock)
        {
            ThrowIfDisposed();
            try
            {
                return inner.Read(buffer);
            }
            catch (CryptographicException exception)
            {
                throw new IOException("Şifreli dosya bozuk.", exception);
            }
        }
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override long Seek(long offset, SeekOrigin origin) => Use(() => inner.Seek(offset, origin));

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (_lock)
            {
                if (_isDisposed)
                {
                    return;
                }

                _isDisposed = true;
                inner.Dispose();
            }

            closed(this);
        }

        base.Dispose(disposing);
    }

    private long Use(Func<long> action)
    {
        lock (_lock)
        {
            ThrowIfDisposed();
            return action();
        }
    }

    private void ThrowIfDisposed()
    {
        if (_isDisposed)
        {
            throw new IOException("Dosya kapatıldı veya hesap kilitli.");
        }
    }
}
