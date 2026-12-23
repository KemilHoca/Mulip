namespace Mulip.Infrastructure.Audio;

/// <summary>
/// MP3'ü ses kitaplığıyla çözer ama ileri sarmayı kendi yapar. Kitaplığın sarması değişken bit hızlı dosyalarda 0,2 saniyeye kadar
/// sapıyordu; konum ve şarkı sözleri kayardı. Burada kareler sayılır, istenen yerin biraz öncesinden çözülür ve fazlası atılır.
/// </summary>
/// <param name="open">Verilen akışı baştan çözer.</param>
internal sealed class Mp3Decoder(Stream stream, Func<Stream, IAudioDecoder> open) : IAudioDecoder
{
    /// <summary>
    /// Bir kare önceki karelerin en çok 511 baytını kullanır. En küçük kare 24 bayt olduğu için 32 kare, gereken veriyi ve çözücünün
    /// ısınmasını her zaman kapsar.
    /// </summary>
    private const int WarmUp = 32;

    private readonly float[] _discard = new float[1152 * 2];
    private IAudioDecoder _current = open(new Part(stream, 0, stream.Length));
    private Mp3Index? _index;
    private long? _length;
    private long _position;

    public int SampleRate => _current.SampleRate;

    public int Channels => _current.Channels;

    public long LengthFrames => _length ??= _current.LengthFrames;

    public int Read(Span<float> interleaved)
    {
        // Ortadan açılan akış, dosyanın sonundaki dolguyu kırpmaz; uzunluk burada korunur.
        var frames = (int)Math.Min(interleaved.Length / Channels, LengthFrames - _position);
        if (frames <= 0)
        {
            return 0;
        }

        var read = _current.Read(interleaved[..(frames * Channels)]);
        _position += read;
        return read;
    }

    public bool Seek(long frame)
    {
        if (frame < 0 || frame > LengthFrames)
        {
            return false;
        }

        _index ??= Mp3Index.Read(stream);
        var target = frame + _index.Priming;
        var first = (int)Math.Max(0, Math.Min(target / _index.FrameSize, _index.Offsets.Count) - WarmUp);
        if (first == 0)
        {
            Replace(0);
            _position = 0;
            return Skip(frame);
        }

        var decoded = first + CountLost(first);
        Replace(_index.Offsets[first]);
        _position = frame;
        return Skip(target - ((long)decoded * _index.FrameSize));
    }

    public void Dispose() => _current.Dispose();

    /// <summary>
    /// Ortadan başlayınca ilk kareler, verileri önceki karelerde kaldığı için sessizce atlanır. Kısa bir bölüm sonuna kadar çözülür;
    /// eksik çıkan kare sayısı, atlananların sayısıdır.
    /// </summary>
    private int CountLost(int first)
    {
        var last = Math.Min(first + WarmUp, _index!.Offsets.Count);
        var end = last < _index.Offsets.Count ? _index.Offsets[last] : stream.Length;
        using var part = open(new Part(stream, _index.Offsets[first], end));
        var frames = 0L;
        while (part.Read(_discard) is > 0 and var read)
        {
            frames += read;
        }

        return (int)Math.Max(0, last - first - (frames / _index.FrameSize));
    }

    private void Replace(long offset)
    {
        _ = LengthFrames;
        var next = open(new Part(stream, offset, stream.Length));
        _current.Dispose();
        _current = next;
    }

    private bool Skip(long frames)
    {
        var position = _position;
        while (frames > 0 && _current.Read(_discard.AsSpan(0, (int)Math.Min(frames, 1152) * Channels)) is > 0 and var read)
        {
            frames -= read;
            position += read;
        }

        // Baştan açılan akışta konum atılanlarla ilerler; ortadan açılanda zaten istenen yerdir.
        _position = _position == 0 ? position : _position;
        return frames == 0;
    }

    /// <summary>Dosyanın bir bölümü, kendi başına bir akış gibi. Asıl akışı kapatmaz.</summary>
    private sealed class Part(Stream inner, long start, long end) : Stream
    {
        private long _at;

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => end - start;

        public override long Position
        {
            get => _at;
            set => _at = value;
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var count = (int)Math.Min(buffer.Length, Length - _at);
            if (count <= 0)
            {
                return 0;
            }

            // Asıl akış başka bölümle paylaşılır; her okumada yeri yeniden verilir.
            inner.Position = start + _at;
            var read = inner.Read(buffer[..count]);
            _at += read;
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin) => _at = offset + origin switch
        {
            SeekOrigin.Current => _at,
            SeekOrigin.End => Length,
            _ => 0,
        };

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
