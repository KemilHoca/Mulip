using Mulip.Core.Playback;

namespace Mulip.Infrastructure.Audio;

/// <summary>Bas, orta ve tiz için üç süzgeç (RBJ biquad). Artırılan bant sesi taşırmasın diye genel düzey o kadar düşer.</summary>
internal sealed class Equalizer
{
    private const double BassHz = 120;
    private const double MidHz = 1000;
    private const double TrebleHz = 6000;

    private readonly Biquad _bass;
    private readonly Biquad _mid;
    private readonly Biquad _treble;
    private readonly float _headroom;

    public Equalizer(EqualizerGains gains)
    {
        var (bass, mid, treble) = (Limit(gains.Bass), Limit(gains.Mid), Limit(gains.Treble));
        _bass = Biquad.LowShelf(BassHz, bass);
        _mid = Biquad.Peak(MidHz, mid, 0.7);
        _treble = Biquad.HighShelf(TrebleHz, treble);
        _headroom = (float)Math.Pow(10, -Math.Max(0, Math.Max(bass, Math.Max(mid, treble))) / 20);
    }

    public void Process(Span<float> stereo)
    {
        for (var index = 0; index + 1 < stereo.Length; index += 2)
        {
            stereo[index] = _treble.Left(_mid.Left(_bass.Left(stereo[index] * _headroom)));
            stereo[index + 1] = _treble.Right(_mid.Right(_bass.Right(stereo[index + 1] * _headroom)));
        }
    }

    private static double Limit(double gain) => Math.Clamp(gain, -EqualizerGains.Limit, EqualizerGains.Limit);

    private sealed class Biquad
    {
        private readonly double _b0, _b1, _b2, _a1, _a2;
        private double _left1, _left2, _right1, _right2;

        private Biquad(double b0, double b1, double b2, double a0, double a1, double a2) =>
            (_b0, _b1, _b2, _a1, _a2) = (b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0);

        public static Biquad Peak(double frequency, double gain, double q)
        {
            var (a, cos, sin) = Terms(frequency, gain);
            var alpha = sin / (2 * q);
            return new(1 + (alpha * a), -2 * cos, 1 - (alpha * a), 1 + (alpha / a), -2 * cos, 1 - (alpha / a));
        }

        public static Biquad LowShelf(double frequency, double gain)
        {
            var (a, cos, sin) = Terms(frequency, gain);
            var slope = Math.Sqrt(a) * sin * Math.Sqrt(2);
            return new(
                a * (a + 1 - ((a - 1) * cos) + slope), 2 * a * (a - 1 - ((a + 1) * cos)), a * (a + 1 - ((a - 1) * cos) - slope),
                a + 1 + ((a - 1) * cos) + slope, -2 * (a - 1 + ((a + 1) * cos)), a + 1 + ((a - 1) * cos) - slope);
        }

        public static Biquad HighShelf(double frequency, double gain)
        {
            var (a, cos, sin) = Terms(frequency, gain);
            var slope = Math.Sqrt(a) * sin * Math.Sqrt(2);
            return new(
                a * (a + 1 + ((a - 1) * cos) + slope), -2 * a * (a - 1 + ((a + 1) * cos)), a * (a + 1 + ((a - 1) * cos) - slope),
                a + 1 - ((a - 1) * cos) + slope, 2 * (a - 1 - ((a + 1) * cos)), a + 1 - ((a - 1) * cos) - slope);
        }

        public float Left(float input) => Step(input, ref _left1, ref _left2);

        public float Right(float input) => Step(input, ref _right1, ref _right2);

        private float Step(double input, ref double state1, ref double state2)
        {
            var output = (_b0 * input) + state1;
            state1 = (_b1 * input) - (_a1 * output) + state2;
            state2 = (_b2 * input) - (_a2 * output);
            return (float)output;
        }

        private static (double A, double Cos, double Sin) Terms(double frequency, double gain)
        {
            var angle = 2 * Math.PI * frequency / AudioFormatInfo.SampleRate;
            return (Math.Pow(10, gain / 40), Math.Cos(angle), Math.Sin(angle));
        }
    }
}
