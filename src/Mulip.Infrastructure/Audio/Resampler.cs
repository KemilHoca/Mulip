namespace Mulip.Infrastructure.Audio;

/// <summary>
/// Çözücünün verdiği sesi 48 kHz stereo yapar. Pencerelenmiş sinc süzgeci kullanır; basit doğrusal
/// ara değerlemenin tizlerde yarattığı bozulma oluşmaz.
/// </summary>
internal sealed class Resampler
{
    private const int Phases = 256;
    private const int HalfTaps = 24;
    private const double KaiserBeta = 9;

    private readonly IAudioDecoder _decoder;
    private readonly double _step;
    private readonly int _half;
    private readonly float[]? _kernel;
    private readonly float[] _raw;
    private readonly float[] _history;
    private int _filled;
    private double _position;
    private bool _isDrained;

    public Resampler(IAudioDecoder decoder)
    {
        _decoder = decoder;
        _step = (double)decoder.SampleRate / AudioFormatInfo.SampleRate;

        // Hız düşerken süzgeç genişler ve 48 kHz'in taşıyamayacağı tizleri keser.
        var scale = Math.Max(1, _step);
        _half = (int)Math.Ceiling(HalfTaps * scale);
        _kernel = decoder.SampleRate == AudioFormatInfo.SampleRate ? null : CreateKernel(_half, 1 / scale);
        _raw = new float[4096 * decoder.Channels];
        _history = new float[(4096 + (4 * _half)) * 2];
        Reset();
    }

    public long LengthFrames => (long)(_decoder.LengthFrames / _step);

    /// <returns>Yazılan kare sayısı; parça bittiyse 0.</returns>
    public int Read(Span<float> stereo)
    {
        var frames = stereo.Length / 2;
        if (_kernel is null)
        {
            return ReadStereo(stereo[..(frames * 2)]);
        }

        for (var frame = 0; frame < frames; frame++)
        {
            while ((int)_position + _half + 1 > _filled)
            {
                if (_isDrained || !Fill())
                {
                    return frame;
                }
            }

            Interpolate(stereo.Slice(frame * 2, 2));
            _position += _step;
        }

        return frames;
    }

    public bool Seek(long outputFrame)
    {
        Reset();
        var target = outputFrame * _step;
        var start = Math.Max(0, (long)target - _half);
        if (!_decoder.Seek(start))
        {
            return false;
        }

        _position += target - start;
        return true;
    }

    private void Reset()
    {
        // Parçanın başında süzgecin sol yarısı sessizlik görür.
        Array.Clear(_history);
        _filled = _half;
        _position = _half;
        _isDrained = false;
    }

    private bool Fill()
    {
        // Artık kullanılmayacak eski kareler atılır.
        var keepFrom = (int)_position - _half;
        if (keepFrom > 0)
        {
            _history.AsSpan(keepFrom * 2, (_filled - keepFrom) * 2).CopyTo(_history);
            _filled -= keepFrom;
            _position -= keepFrom;
        }

        var space = Math.Min(4096, (_history.Length / 2) - _filled);
        var read = ReadStereo(_history.AsSpan(_filled * 2, space * 2));
        if (read == 0)
        {
            // Son kareler de süzgeçten tam geçsin diye sona sessizlik eklenir.
            _history.AsSpan(_filled * 2, _half * 2).Clear();
            _filled += _half;
            _isDrained = true;
            return true;
        }

        _filled += read;
        return true;
    }

    private void Interpolate(Span<float> output)
    {
        var whole = (int)_position;
        var phase = (_position - whole) * Phases;
        var index = (int)phase;
        var blend = (float)(phase - index);
        var taps = 2 * _half;
        var first = _kernel.AsSpan(index * taps, taps);
        var second = _kernel.AsSpan((index + 1) * taps, taps);
        var source = _history.AsSpan((whole - _half + 1) * 2, taps * 2);

        float left = 0, right = 0;
        for (var tap = 0; tap < taps; tap++)
        {
            var weight = first[tap] + (blend * (second[tap] - first[tap]));
            left += weight * source[tap * 2];
            right += weight * source[(tap * 2) + 1];
        }

        output[0] = left;
        output[1] = right;
    }

    private int ReadStereo(Span<float> stereo)
    {
        var channels = _decoder.Channels;
        if (channels == 2)
        {
            return _decoder.Read(stereo);
        }

        var frames = _decoder.Read(_raw.AsSpan(0, Math.Min(_raw.Length, stereo.Length / 2 * channels)));
        for (var frame = 0; frame < frames; frame++)
        {
            Downmix(_raw.AsSpan(frame * channels, channels), stereo.Slice(frame * 2, 2));
        }

        return frames;
    }

    /// <summary>FLAC kanal sırası: sol, sağ, orta, bas, arka sol, arka sağ, yan sol, yan sağ (7 kanalda arka orta, yan sol, yan sağ).</summary>
    private static void Downmix(ReadOnlySpan<float> source, Span<float> output)
    {
        const float Half = 0.7071f;
        if (source.Length == 1)
        {
            output[0] = output[1] = source[0];
            return;
        }

        var (left, right) = (source[0], source[1]);
        var weight = 1f;
        if (source.Length is 3 or >= 5)
        {
            left += Half * source[2];
            right += Half * source[2];
            weight += Half;
        }

        var surround = source.Length switch { 4 => 2, 5 => 3, 7 => 5, >= 6 => 4, _ => source.Length };
        for (var channel = surround; channel + 1 < source.Length; channel += 2)
        {
            left += Half * source[channel];
            right += Half * source[channel + 1];
            weight += Half;
        }

        // Toplam hiçbir koşulda taşmaz.
        output[0] = left / weight;
        output[1] = right / weight;
    }

    private static float[] CreateKernel(int half, double cutoff)
    {
        var taps = 2 * half;
        var kernel = new float[(Phases + 1) * taps];
        for (var phase = 0; phase <= Phases; phase++)
        {
            var sum = 0.0;
            for (var tap = 0; tap < taps; tap++)
            {
                var distance = tap - half + 1 - ((double)phase / Phases);
                var value = Sinc(distance * cutoff * 0.95) * Kaiser(distance / half);
                kernel[(phase * taps) + tap] = (float)value;
                sum += value;
            }

            // Her fazda toplam kazanç tam 1 olur; ses düzeyi dalgalanmaz.
            for (var tap = 0; tap < taps; tap++)
            {
                kernel[(phase * taps) + tap] /= (float)sum;
            }
        }

        return kernel;
    }

    private static double Sinc(double x) => Math.Abs(x) < 1e-9 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);

    private static double Kaiser(double x) =>
        Math.Abs(x) >= 1 ? 0 : Bessel(KaiserBeta * Math.Sqrt(1 - (x * x))) / Bessel(KaiserBeta);

    private static double Bessel(double x)
    {
        double sum = 1, term = 1;
        for (var k = 1; k < 30; k++)
        {
            term *= x / 2 / k * (x / 2 / k);
            sum += term;
        }

        return sum;
    }
}
