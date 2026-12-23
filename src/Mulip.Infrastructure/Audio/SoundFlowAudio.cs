using System.Diagnostics;
using SoundFlow.Abstracts;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Enums;
using SoundFlow.Interfaces;
using SoundFlow.Structs;

namespace Mulip.Infrastructure.Audio;

/// <summary>
/// SoundFlow (miniaudio) ile FLAC ve MP3 çözme ve hoparlöre verme. Kitaplığın kullanıldığı tek dosyadır;
/// gerekirse yalnız burası değiştirilir.
/// </summary>
internal sealed class SoundFlowAudio : IAudioOutput, IAudioDecoderFactory
{
    private const string Mp3 = "mp3";
    private static readonly TimeSpan StallLimit = TimeSpan.FromSeconds(1.5);

    private readonly Lock _lock = new();
    private MiniAudioEngine? _engine;
    private AudioPlaybackDevice? _device;
    private SourceComponent? _component;
    private string? _deviceName;

    /// <summary>Arka planda süren veya biten son aygıt denetimi; aygıt kapanınca sonucu sayılmaz.</summary>
    private Task<bool>? _check;

    public IAudioDecoder Open(Stream stream)
    {
        // Biçim söylenmezse kitaplık sesi kendi basit süzgeciyle 48 kHz stereo yapar; özgün hızı açıkça istenir.
        var (name, format) = ReadFormat(stream);
        return name == Mp3 ? new Mp3Decoder(stream, part => Create(part, name, format)) : Create(stream, name, format);
    }

    private NativeDecoder Create(Stream stream, string name, AudioFormat format)
    {
        var guarded = new GuardedStream(stream);
        ISoundDecoder decoder;
        lock (_lock)
        {
            try
            {
                decoder = Engine().CreateDecoder(guarded, name, format);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                throw new InvalidDataException("Müzik dosyası açılamadı.", exception);
            }
        }

        return new NativeDecoder(decoder, format, guarded);
    }

    public void Start(IAudioSource source)
    {
        lock (_lock)
        {
            Close();
            try
            {
                var engine = Engine();
                engine.UpdateAudioDevicesInfo();
                var format = new AudioFormat
                {
                    SampleRate = AudioFormatInfo.SampleRate,
                    Channels = AudioFormatInfo.Channels,
                    Format = SampleFormat.F32,
                    Layout = ChannelLayout.Stereo,
                };
                _device = engine.InitializePlaybackDevice(null, format);
                _component = new SourceComponent(engine, format, source);
                _device.MasterMixer.AddComponent(_component);
                _device.Start();
                _deviceName = DefaultDeviceName(engine);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                Close();
                throw new IOException("Ses aygıtı açılamadı.", exception);
            }
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            Close();
        }
    }

    /// <summary>
    /// Aygıt listesini okumak yaklaşık 50 ms sürer. Arayüzde yapılınca ekrandaki her hareket 2 saniyede bir takılıyordu
    /// (22.12.2026, 4. madde); liste bu yüzden arka planda okunur ve burada bir önceki denetimin sonucu söylenir.
    /// </summary>
    public bool IsHealthy()
    {
        if (_component is not { } component || component.SinceLastCall > StallLimit)
        {
            return false;
        }

        if (_check is { IsCompleted: false })
        {
            return true;
        }

        var isHealthy = _check?.Result ?? true;
        _check = Task.Run(() => IsDevicePresent(component));
        return isHealthy;
    }

    /// <summary>Kullanılan aygıt listeden kaybolduysa (kulaklık çıkarıldı) ses hoparlörden devam etmemelidir.</summary>
    private bool IsDevicePresent(SourceComponent component)
    {
        lock (_lock)
        {
            if (_engine is null || _component != component)
            {
                return true;
            }

            try
            {
                _engine.UpdateAudioDevicesInfo();
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // Liste okunamadıysa bir şey söylenemez; ses kesilirse bunu süre sınırı (StallLimit) yakalar.
                return true;
            }

            if (_deviceName is not null && _engine.PlaybackDevices.All(device => device.Name != _deviceName))
            {
                return false;
            }

            _deviceName = DefaultDeviceName(_engine);
            return true;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            Close();
            _engine?.Dispose();
            _engine = null;
        }
    }

    /// <summary>FLAC'ın zorunlu ilk bloğundan (STREAMINFO) veya MP3'ün ilk karesinden örnekleme hızını ve kanal sayısını okur.</summary>
    private static (string Name, AudioFormat Format) ReadFormat(Stream stream)
    {
        Span<byte> header = stackalloc byte[26];
        stream.Position = 0;
        var isComplete = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length;
        stream.Position = 0;
        if (isComplete && Mp3Header.Read(header) is { } mp3)
        {
            return (Mp3, CreateFormat(mp3.SampleRate, mp3.Channels));
        }

        if (!isComplete || !header.StartsWith("fLaC"u8) || (header[4] & 0x7F) != 0)
        {
            throw new InvalidDataException("Dosya FLAC veya MP3 değil.");
        }

        // 20 bit örnekleme hızı, ardından 3 bit (kanal sayısı - 1).
        var sampleRate = (header[18] << 12) | (header[19] << 4) | (header[20] >> 4);
        var channels = ((header[20] >> 1) & 0x07) + 1;
        return sampleRate > 0
            ? ("flac", CreateFormat(sampleRate, channels))
            : throw new InvalidDataException("FLAC başlığı geçersiz.");
    }

    private static AudioFormat CreateFormat(int sampleRate, int channels) => new()
    {
        SampleRate = sampleRate,
        Channels = channels,
        Format = SampleFormat.F32,
        Layout = AudioFormat.GetLayoutFromChannels(channels),
    };

    private static string? DefaultDeviceName(MiniAudioEngine engine) =>
        engine.PlaybackDevices.Where(device => device.IsDefault).Select(device => device.Name).FirstOrDefault();

    private MiniAudioEngine Engine() => _engine ??= new MiniAudioEngine();

    private void Close()
    {
        try
        {
            _device?.Stop();
            _device?.Dispose();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Çıkarılmış aygıtın kapanışı hata verebilir; kaynak zaten gitmiştir.
        }

        _device = null;
        _component = null;
        _check = null;
    }

    private sealed class SourceComponent(AudioEngine engine, AudioFormat format, IAudioSource source) : SoundComponent(engine, format)
    {
        private long _lastCall = Stopwatch.GetTimestamp();

        public TimeSpan SinceLastCall => Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastCall));

        protected override void GenerateAudio(Span<float> buffer, int channels)
        {
            Interlocked.Exchange(ref _lastCall, Stopwatch.GetTimestamp());
            source.Render(buffer);
        }
    }

    private sealed class NativeDecoder(ISoundDecoder decoder, AudioFormat format, GuardedStream stream) : IAudioDecoder
    {
        public int SampleRate => format.SampleRate;

        public int Channels => format.Channels;

        public long LengthFrames => decoder.Length / format.Channels;

        public int Read(Span<float> interleaved)
        {
            var samples = decoder.Decode(interleaved);
            stream.ThrowIfFailed();
            return samples / format.Channels;
        }

        public bool Seek(long frame)
        {
            var succeeded = decoder.Seek(checked((int)(frame * format.Channels)));
            stream.ThrowIfFailed();
            return succeeded;
        }

        public void Dispose() => decoder.Dispose();
    }

    /// <summary>
    /// Kitaplık akışı yerel koddan okur; oradan geçen bir C# hatası uygulamayı çökertirdi. Hata burada tutulur,
    /// kitaplığa "dosya bitti" denir ve çağrı dönünce yeniden fırlatılır.
    /// </summary>
    private sealed class GuardedStream(Stream inner) : Stream
    {
        private Exception? _failure;

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => Try(() => inner.Length);

        public override long Position
        {
            get => Try(() => inner.Position);
            set => Try(() => inner.Position = value);
        }

        public void ThrowIfFailed()
        {
            if (_failure is { } failure)
            {
                throw new IOException("Müzik dosyası okunamadı.", failure);
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => Try(() => inner.Read(buffer, offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (_failure is not null)
            {
                return 0;
            }

            try
            {
                return inner.Read(buffer);
            }
            catch (Exception exception)
            {
                _failure = exception;
                return 0;
            }
        }

        public override long Seek(long offset, SeekOrigin origin) => Try(() => inner.Seek(offset, origin));

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private T? Try<T>(Func<T> read)
        {
            if (_failure is not null)
            {
                return default;
            }

            try
            {
                return read();
            }
            catch (Exception exception)
            {
                _failure = exception;
                return default;
            }
        }
    }
}
