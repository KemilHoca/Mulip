using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Mulip.Desktop.Views;

/// <summary>
/// Karşılama ekranının arka planı: yavaşça süzülen, parlayıp sönen küçük parçacıklar (Belge 04 §14).
/// Hesap açılırken merkezden dışarı dağılır. Pencere arka plandayken durur; hareket azaltılınca sabit bir görüntü çizer.
/// </summary>
public sealed class ParticleField : Control
{
    public static readonly StyledProperty<bool> IsDispersingProperty =
        AvaloniaProperty.Register<ParticleField, bool>(nameof(IsDispersing));

    public static readonly StyledProperty<bool> IsStillProperty =
        AvaloniaProperty.Register<ParticleField, bool>(nameof(IsStill));

    private const int Count = 110;
    private const double MaxStepSeconds = 0.1;

    /// <summary>Yavaş hareket için yeterli; ekran hızında çizmek işlemciyi boşa yorar.</summary>
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(33);

    private static readonly Color[] Colors = [Color.Parse("#E8EEF6"), Color.Parse("#2CCB9C"), Color.Parse("#00A878")];

    private readonly Particle[] _particles = new Particle[Count];
    private readonly ImmutableBrushCache _brushes = new(Colors);
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();
    private double _time;
    private double _dispersion;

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
                Color: random.NextDouble() < 0.62 ? 0 : random.Next(1, Colors.Length));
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

    public override void Render(DrawingContext context)
    {
        var (width, height) = Bounds.Size;
        var centre = new Point(width / 2, height / 2);
        foreach (var particle in _particles)
        {
            // Yukarı doğru yavaş süzülme; üstten çıkan alttan girer.
            var x = particle.X + (Math.Sin((_time * 0.15) + particle.Phase) * 0.012);
            var y = particle.Y - (_time * particle.Speed);
            y -= Math.Floor(y);

            var position = new Point(x * width, y * height);
            position += (position - centre) * (_dispersion * _dispersion * 1.8);

            var glow = 0.35 + (0.45 * ((Math.Sin((_time * 0.7) + particle.Phase) + 1) / 2));
            var opacity = glow * Math.Max(0, 1 - _dispersion);
            context.DrawEllipse(_brushes.Get(particle.Color, opacity), null, position, particle.Radius, particle.Radius);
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
    }

    private void UpdateTimer(bool isAttached)
    {
        _timer.IsEnabled = isAttached && !IsStill;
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
        InvalidateVisual();
    }

    private readonly record struct Particle(double X, double Y, double Radius, double Speed, double Phase, int Color);

    /// <summary>Her karede yüzlerce fırça üretmemek için saydamlık 16 basamağa yuvarlanır.</summary>
    private sealed class ImmutableBrushCache(Color[] colors)
    {
        private const int Steps = 16;

        private readonly IBrush[,] _brushes = Create(colors);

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
