using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Mulip.Desktop.Views;

/// <summary>
/// Karşılama ekranının arka planı: yavaşça süzülen, parlayıp sönen küçük parçacıklar (Belge 04 §14).
/// Renkleri temadan ve vurgu renginden gelir. Hesap oluştururken her adımda alan bir parça ileri (sola ve yukarı) kayar;
/// hesap açılırken merkezden dışarı dağılır. Pencere arka plandayken durur; hareket azaltılınca sabit bir görüntü çizer.
/// </summary>
public sealed class ParticleField : Control
{
    public static readonly StyledProperty<bool> IsDispersingProperty =
        AvaloniaProperty.Register<ParticleField, bool>(nameof(IsDispersing));

    public static readonly StyledProperty<bool> IsStillProperty =
        AvaloniaProperty.Register<ParticleField, bool>(nameof(IsStill));

    /// <summary>Hesap oluşturmada ilerleme, 0 ile 1 arası.</summary>
    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<ParticleField, double>(nameof(Progress));

    /// <summary>Parçacıkların çoğunun rengi (soluk yazı rengi).</summary>
    public static readonly StyledProperty<IBrush?> InkProperty =
        AvaloniaProperty.Register<ParticleField, IBrush?>(nameof(Ink));

    /// <summary>Parçacıkların bir kısmının rengi (vurgu rengi).</summary>
    public static readonly StyledProperty<IBrush?> GlowProperty =
        AvaloniaProperty.Register<ParticleField, IBrush?>(nameof(Glow));

    private const int Count = 150;

    /// <summary>İlerleme tamamlanınca alanın kaydığı pay (genişliğin ve yüksekliğin oranı).</summary>
    private const double DriftX = 0.35;
    private const double DriftY = 0.12;
    private const double MaxStepSeconds = 0.1;

    /// <summary>Yavaş hareket için yeterli; ekran hızında çizmek işlemciyi boşa yorar.</summary>
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(33);

    private static readonly Color[] DefaultColors = [Color.Parse("#E8EEF6"), Color.Parse("#2CCB9C"), Color.Parse("#00A878")];

    private readonly Particle[] _particles = new Particle[Count];
    private ImmutableBrushCache _brushes = new(DefaultColors);
    private double _drift;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();
    private double _time;
    private double _dispersion;
    private bool _isHeld;

    static ParticleField() => AffectsRender<ParticleField>(IsStillProperty, IsDispersingProperty);

    public ParticleField()
    {
        // Sabit tohum: her açılışta aynı dengeli dağılım.
        var random = new Random(20261216);
        for (var index = 0; index < Count; index++)
        {
            _particles[index] = new Particle(
                X: random.NextDouble(),
                Y: random.NextDouble(),
                Radius: 0.6 + (Math.Pow(random.NextDouble(), 3) * 2.6),
                Speed: 0.004 + (random.NextDouble() * 0.010),
                Phase: random.NextDouble() * Math.Tau,
                Color: random.NextDouble() < 0.62 ? 0 : random.Next(1, DefaultColors.Length));
        }

        _timer = new DispatcherTimer(FrameInterval, DispatcherPriority.Background, OnFrame);
        _timer.Stop();
        ClipToBounds = true;
        IsHitTestVisible = false;
    }

    public bool IsDispersing
    {
        get => GetValue(IsDispersingProperty);
        set => SetValue(IsDispersingProperty, value);
    }

    public bool IsStill
    {
        get => GetValue(IsStillProperty);
        set => SetValue(IsStillProperty, value);
    }

    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public IBrush? Ink
    {
        get => GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    public IBrush? Glow
    {
        get => GetValue(GlowProperty);
        set => SetValue(GlowProperty, value);
    }

    /// <summary>Giriş animasyonu bu parçacıkları kendisi yerlerine götürürken alan boş ve durgundur.</summary>
    public bool IsHeld
    {
        get => _isHeld;
        set
        {
            _isHeld = value;
            UpdateTimer(TopLevel.GetTopLevel(this) is not null);
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        if (_isHeld)
        {
            return;
        }

        foreach (var (particle, position, opacity) in Places())
        {
            context.DrawEllipse(_brushes.Get(particle.Color, opacity), null, position, particle.Radius, particle.Radius);
        }
    }

    /// <summary>Parçacıkların şu anki yeri ve görünümü.</summary>
    public IReadOnlyList<Speck> Snapshot() =>
        [.. Places().Select(place => new Speck(place.Position, place.Particle.Radius, _brushes.ColorOf(place.Particle.Color), place.Opacity))];

    private IEnumerable<(Particle Particle, Point Position, double Opacity)> Places()
    {
        var (width, height) = Bounds.Size;
        var centre = new Point(width / 2, height / 2);
        foreach (var particle in _particles)
        {
            // Yukarı doğru yavaş süzülme; üstten çıkan alttan girer.
            var x = particle.X + (Math.Sin((_time * 0.15) + particle.Phase) * 0.012) - (_drift * DriftX);
            var y = particle.Y - (_time * particle.Speed) - (_drift * DriftY);
            x -= Math.Floor(x);
            y -= Math.Floor(y);

            var position = new Point(x * width, y * height);
            position += (position - centre) * (_dispersion * _dispersion * 1.8);

            var glow = 0.35 + (0.45 * ((Math.Sin((_time * 0.7) + particle.Phase) + 1) / 2));
            yield return (particle, position, glow * Math.Max(0, 1 - _dispersion));
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateTimer(isAttached: true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        UpdateTimer(isAttached: false);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsStillProperty)
        {
            UpdateTimer(TopLevel.GetTopLevel(this) is not null);
        }
        else if (change.Property == ProgressProperty && IsStill)
        {
            // Hareket yokken yeni yerine hemen geçer.
            _drift = Progress;
            InvalidateVisual();
        }
        else if (change.Property == InkProperty || change.Property == GlowProperty)
        {
            var glow = ColorOf(Glow, DefaultColors[2]);
            _brushes = new ImmutableBrushCache([ColorOf(Ink, DefaultColors[0]), Mix(glow, ColorOf(Ink, DefaultColors[0]), 0.3), glow]);
            InvalidateVisual();
        }
    }

    private void UpdateTimer(bool isAttached)
    {
        _timer.IsEnabled = isAttached && !IsStill && !_isHeld;
        _clock.Restart();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var elapsed = Math.Min(_clock.Elapsed.TotalSeconds, MaxStepSeconds);
        _clock.Restart();
        if (TopLevel.GetTopLevel(this) is Window { IsActive: false })
        {
            return;
        }

        _time += elapsed;
        _dispersion = Math.Clamp(_dispersion + (IsDispersing ? elapsed * 1.6 : -elapsed * 3), 0, 1);

        // Adım değişince alan yumuşakça yeni yerine kayar (yaklaşık 0,6 saniyede).
        _drift += (Progress - _drift) * Math.Min(1, elapsed * 5);
        InvalidateVisual();
    }

    private static Color ColorOf(IBrush? brush, Color fallback) => brush is ISolidColorBrush solid ? solid.Color : fallback;

    private static Color Mix(Color color, Color other, double amount) => Color.FromRgb(
        (byte)(color.R + ((other.R - color.R) * amount)),
        (byte)(color.G + ((other.G - color.G) * amount)),
        (byte)(color.B + ((other.B - color.B) * amount)));

    private readonly record struct Particle(double X, double Y, double Radius, double Speed, double Phase, int Color);

    /// <summary>Her karede yüzlerce fırça üretmemek için saydamlık 16 basamağa yuvarlanır.</summary>
    private sealed class ImmutableBrushCache(Color[] colors)
    {
        private const int Steps = 16;

        private readonly IBrush[,] _brushes = Create(colors);

        public Color ColorOf(int color) => colors[color];

        public IBrush Get(int color, double opacity) => _brushes[color, (int)Math.Round(Math.Clamp(opacity, 0, 1) * Steps)];

        private static IBrush[,] Create(Color[] colors)
        {
            var brushes = new IBrush[colors.Length, Steps + 1];
            for (var color = 0; color < colors.Length; color++)
            {
                for (var step = 0; step <= Steps; step++)
                {
                    brushes[color, step] = new SolidColorBrush(colors[color], (double)step / Steps).ToImmutable();
                }
            }

            return brushes;
        }
    }
}
