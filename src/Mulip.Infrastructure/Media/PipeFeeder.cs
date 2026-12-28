using Mulip.Application.Import;

namespace Mulip.Infrastructure.Media;

/// <summary>
/// Mulip'in okuduğu akışı FFmpeg'in standart girdisine yazar. FFmpeg dosyayı kendisi açmadığı için şifreli içerik diske çözülmez ve
/// çalan dosya da silinebilir.
/// </summary>
internal sealed class PipeFeeder
{
    private readonly Thread _thread;
    private volatile bool _isStopping;
    private volatile Exception? _failure;

    /// <param name="source">İş bitince veya durdurulunca kapatılır.</param>
    public PipeFeeder(Stream source, Stream input, string name)
    {
        _thread = new Thread(() =>
        {
            using (source)
            {
                _failure = Copy(source, input, () => _isStopping);
            }
        })
        {
            IsBackground = true, Name = name,
        };
        _thread.Start();
    }

    /// <summary>Kaynağı okurken oluşan hata; borunun kapanması hata sayılmaz.</summary>
    public Exception? Failure => _failure;

    /// <summary>Süreç çıktısını bitirdikten sonra çağrılır; hatanın yazılmasını bekler.</summary>
    public Exception? WaitForFailure()
    {
        _thread.Join();
        return _failure;
    }

    /// <summary>Süreç durdurulduktan sonra çağrılır; dönünce kaynağa artık dokunulmaz.</summary>
    /// <param name="kill">Borunun öteki ucunu kapatır; yoksa bekleyen yazma bitmez.</param>
    public void Stop(Action kill)
    {
        _isStopping = true;
        kill();
        _thread.Join();
    }

    /// <summary>Kaynağı sonuna kadar yazar ve girdiyi kapatır.</summary>
    /// <returns>Kaynak okunamadıysa hata. Süreç girdiyi erken kapattıysa <c>null</c>: gereken kadarını almıştır.</returns>
    public static Exception? Copy(Stream source, Stream input, Func<bool> isStopping)
    {
        var buffer = new byte[64 * 1024];
        try
        {
            using (input)
            {
                while (!isStopping())
                {
                    int read;
                    try
                    {
                        read = source.Read(buffer, 0, buffer.Length);
                    }
                    catch (Exception exception) when (exception is not OutOfMemoryException)
                    {
                        return exception;
                    }

                    if (read == 0)
                    {
                        break;
                    }

                    input.Write(buffer, 0, read);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or UnauthorizedAccessException)
        {
            // Süreç kapanınca boru kopar; sürecin kendi hatası ayrıca anlaşılır.
        }
        finally
        {
            Array.Clear(buffer);
        }

        return null;
    }
}

/// <summary>Yalnız ileri okunan akışların ortak bölümü.</summary>
internal abstract class ForwardStream : Stream
{
    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

/// <summary>Kaynağın verilen bölümlerini art arda okur; ör. parçalı MP4'ün başlığı ve istenen parçadan sonrası.</summary>
/// <param name="ownsSource">Kapanınca kaynağı da kapatır.</param>
internal sealed class SplicedStream(Stream source, IReadOnlyList<(long Offset, long Length)> parts, bool ownsSource) : ForwardStream
{
    private int _part;
    private long _read;

    public override int Read(Span<byte> buffer)
    {
        while (_part < parts.Count && _read == parts[_part].Length)
        {
            (_part, _read) = (_part + 1, 0);
        }

        if (_part == parts.Count || buffer.IsEmpty)
        {
            return 0;
        }

        var (offset, length) = parts[_part];
        source.Position = offset + _read;
        var read = source.Read(buffer[..(int)Math.Min(buffer.Length, length - _read)]);
        _read += read;
        return read > 0 ? read : throw new EndOfStreamException();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && ownsSource)
        {
            source.Dispose();
        }

        base.Dispose(disposing);
    }
}
