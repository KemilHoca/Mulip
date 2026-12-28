using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using Mulip.Application.Import;
using Mulip.Application.Videos;
using Mulip.Infrastructure.Media;

namespace Mulip.Infrastructure.Videos;

/// <summary>
/// Videoyu ayrı bir FFmpeg sürecinde çözüp birkaç kareyi önden hazır tutar. Kareler alınmazsa okuma durur, dolan
/// boru yüzünden süreç de bekler; duraklatılan video işlemci harcamaz.
/// </summary>
internal sealed class FrameReader : IDisposable
{
    private const int Capacity = 4;

    /// <summary>Küçük tamponlu boruda büyük kareler saniyede 10 kareye düşüyor (ölçüldü).</summary>
    private const int PipeBuffer = 16 * 1024 * 1024;

    private readonly FfmpegRunner _ffmpeg;
    private readonly Process _process;
    private readonly PipeFeeder? _feeder;
    private readonly NamedPipeServerStream? _pipe;
    private readonly TimeSpan _start;
    private readonly double _frameRate;
    private readonly object _lock = new();
    private readonly Queue<(long Index, byte[] Pixels)> _ready = new();
    private readonly Stack<byte[]> _free = new();
    private (long Index, byte[] Pixels)? _shown;
    private bool _isDisposed;
    private bool _hasEnded;
    private bool _isBroken;

    public FrameReader(FfmpegRunner ffmpeg, VideoRequest request, TimeSpan start, int width, int height)
    {
        _ffmpeg = ffmpeg;
        _start = start;
        _frameRate = Math.Min(request.Info.FrameRate, 60);
        for (var i = 0; i < Capacity; i++)
        {
            _free.Push(new byte[width * height * 4]);
        }

        var output = "pipe:1";
        if (OperatingSystem.IsWindows())
        {
            var name = $"mulip-{Guid.NewGuid():N}";
            _pipe = new NamedPipeServerStream(
                name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly,
                PipeBuffer, PipeBuffer);
            output = $@"\\.\pipe\{name}";
        }

        VideoInput? input = null;
        try
        {
            // Canvas ön izlemesi kullanıcının kendi dosyasını da gösterir.
            input = VideoInput.Open(request.Source, start, FfmpegRunner.VideoFormats, request.IsLoop);
            var rate = _frameRate.ToString("0.######", CultureInfo.InvariantCulture);
            _process = ffmpeg.Start(
            [
                // Bellek, çözme iş parçacığı sayısıyla artar; bu kadarı 4K için de yeterlidir.
                "-hide_banner", "-v", "error", "-y", "-threads", request.IsLoop ? "2" : "6",
                .. input.Arguments,
                "-map", "0:v:0", "-an",
                "-vf", $"{input.VideoFilter}fps={rate}:start_time=0,scale={width}:{height}:flags=bilinear",
                "-pix_fmt", "bgra", "-f", "rawvideo", output,
            ], keepsInput: input.Feed is not null);
        }
        catch
        {
            input?.Feed?.Dispose();
            _pipe?.Dispose();
            throw;
        }

        if (input.Feed is { } feed)
        {
            _feeder = new PipeFeeder(feed, _process.StandardInput.BaseStream, "Mulip video okuma");
        }

        new Thread(Read) { IsBackground = true, Name = "Mulip video" }.Start();
    }

    /// <summary>Gösterilecek ilk kare hazır veya video bitti.</summary>
    public bool IsReady
    {
        get
        {
            lock (_lock)
            {
                return _ready.Count > 0 || _shown is not null || _hasEnded;
            }
        }
    }

    /// <summary>Bütün kareler çözüldü ve sıraya alınanlar gösterildi.</summary>
    public bool HasEnded
    {
        get
        {
            lock (_lock)
            {
                return _hasEnded && _ready.Count == 0;
            }
        }
    }

    /// <summary>Dosya açılamadı (hiç kare gelmedi) veya ortasında okunamayan bir bölüm var.</summary>
    public bool HasFailed
    {
        get
        {
            lock (_lock)
            {
                return _hasEnded && _ready.Count == 0 && (_shown is null || _isBroken);
            }
        }
    }

    /// <summary>Zamanı gelmiş en yeni kareyi seçer; geç kalan eskiler atlanır. Kare yenilendiyse kopyalar.</summary>
    /// <param name="shown">Bu okuyucuda en son kopyalanan karenin sırası + 1; hiç kopyalanmadıysa 0.</param>
    public bool TryCopy(TimeSpan position, Span<byte> target, int stride, int width, int height, ref long shown)
    {
        lock (_lock)
        {
            // İlk kare, saat onun anına birkaç ms kala da gösterilir; atlamadan sonra eski görüntü kalmasın.
            var due = (long)Math.Floor(((position - _start).TotalSeconds * _frameRate) + 0.001);
            while (_ready.TryPeek(out var next) && (next.Index <= due || _shown is null))
            {
                if (_shown is { } old)
                {
                    _free.Push(old.Pixels);
                    Monitor.Pulse(_lock);
                }

                _shown = _ready.Dequeue();
            }

            if (_shown is not { } current || current.Index + 1 == shown)
            {
                return false;
            }

            var row = width * 4;
            for (var y = 0; y < height; y++)
            {
                current.Pixels.AsSpan(y * row, row).CopyTo(target[(y * stride)..]);
            }

            shown = current.Index + 1;
            return true;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _ready.Clear();
            _free.Clear();
            _shown = null;
            Monitor.PulseAll(_lock);
        }

        _feeder?.Stop(() => _ffmpeg.Kill(_process));
        _ffmpeg.Release(_process);
        _pipe?.Dispose();
    }

    private void Read()
    {
        try
        {
            if (_pipe is not null)
            {
                // FFmpeg dosyayı açamazsa boruya hiç bağlanmaz; süreç bitince beklemek bırakılır.
                using var exited = new CancellationTokenSource();
                _ = _process.WaitForExitAsync(CancellationToken.None).ContinueWith(_ =>
                {
                    try
                    {
                        exited.Cancel();
                    }
                    catch (ObjectDisposedException)
                    {
                        // Bağlantı zaten kuruldu.
                    }
                }, TaskScheduler.Default);
                _pipe.WaitForConnectionAsync(exited.Token).GetAwaiter().GetResult();
            }

            var stream = (Stream?)_pipe ?? _process.StandardOutput.BaseStream;
            for (long index = 0; Rent() is { } pixels; index++)
            {
                if (stream.ReadAtLeast(pixels, pixels.Length, throwOnEndOfStream: false) < pixels.Length)
                {
                    break;
                }

                lock (_lock)
                {
                    if (_isDisposed)
                    {
                        return;
                    }

                    _ready.Enqueue((index, pixels));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or InvalidOperationException)
        {
            // Süreç durduruldu veya hata verdi; aşağıda "bitti" olarak işaretlenir.
        }

        // Bozuk bölümde durmak, videonun normal sonu gibi görünmemelidir.
        var isBroken = _feeder?.WaitForFailure() is not null;
        lock (_lock)
        {
            (_hasEnded, _isBroken) = (true, isBroken);
        }
    }

    private byte[]? Rent()
    {
        lock (_lock)
        {
            while (_free.Count == 0 && !_isDisposed)
            {
                Monitor.Wait(_lock);
            }

            return _isDisposed ? null : _free.Pop();
        }
    }
}
