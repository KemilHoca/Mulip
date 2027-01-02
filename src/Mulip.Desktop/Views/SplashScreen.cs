using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;

namespace Mulip.Desktop.Views;

/// <summary>Süzülen parçacıklardan birinin o anki görünümü.</summary>
public readonly record struct Speck(Point Place, double Radius, Color Color, double Opacity);

/// <summary>
/// Uygulama ilk açılırken oynayan kısa giriş (22.12.2026): siyah ekranın ortasında logo işareti döner, sola kayarken yazı içinden
/// sağa doğru çıkar, sonra logo bütün pencereye yayılan parçacıklara dağılır. Bir kısmı arkadaki ekranın süzülen parçacıklarının
/// yerine oturur ve onlara dönüşür. Tıklama veya herhangi bir tuş dağılmaya atlar.
/// Çizim, arayüzün iş parçacığında değil <see cref="SplashDrawing"/> içinde yapılır: arkadaki ekran yüklenirken takılmaz.
/// </summary>
public sealed class SplashScreen : Control
{
    /// <summary>Testler animasyonun belli bir anını görebilsin diye değiştirilebilir.</summary>
    public static TimeProvider Clock { get; set; } = TimeProvider.System;

    private readonly IBrush _accent;
    private readonly SplashDrawing _drawing;
    private CompositionCustomVisual? _visual;
    private bool _isPrepared;
    private bool _isSkipped;

    public SplashScreen(IBrush accent)
    {
        _accent = accent.ToImmutable();
        _drawing = new SplashDrawing(Clock, (accent as ISolidColorBrush)?.Color ?? Colors.White);
        _drawing.Preparing += () => Dispatcher.UIThread.Post(Prepare);
        _drawing.Uncovered += () => Dispatcher.UIThread.Post(() => IsHitTestVisible = false);
        _drawing.Finished += () => Dispatcher.UIThread.Post(() => Finished?.Invoke(this, EventArgs.Empty));
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.Arrow);
    }

    /// <summary>Dağılma başlamak üzere: arkadaki ekran görünür olmalı ve parçacıklarının yerini vermelidir.</summary>
    public Func<IReadOnlyList<Speck>>? Uncovering { get; set; }

    /// <summary>Giriş bitti; denetim pencereden kaldırılabilir.</summary>
    public event EventHandler? Finished;

    /// <summary>Oynatılan süre (ms).</summary>
    public double Elapsed => _drawing.Elapsed;

    /// <summary>Logo resminin, tasarımın bir birimine düşen ekran pikseli.</summary>
    public double LogoDensity { get; private set; }

    public bool IsBursting => _isSkipped || Elapsed >= SplashDrawing.BurstStart;

    /// <summary>Beklemeden dağılma aşamasına geçer.</summary>
    public void Skip()
    {
        if (!_isSkipped)
        {
            _isSkipped = true;
            Prepare();
            _visual?.SendHandlerMessage(SplashDrawing.SkipMessage);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (ElementComposition.GetElementVisual(this)?.Compositor is { } compositor)
        {
            _visual = compositor.CreateCustomVisual(_drawing);
            ElementComposition.SetElementChildVisual(this, _visual);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        ElementComposition.SetElementChildVisual(this, null);
        _visual = null;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        _visual?.Size = new Vector(e.NewSize.Width, e.NewSize.Height);
        if (e.NewSize.Width <= 0)
        {
            return;
        }

        // Pencere önce küçük açılıp sonra ekranı kaplayabilir. Resim ilk boyutta kalsaydı büyütülür ve bulanık görünürdü.
        var pixels = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var density = SplashDrawing.LogoScale(e.NewSize.Width) * pixels;
        if (density != LogoDensity)
        {
            LogoDensity = density;
            _visual?.SendHandlerMessage(new SplashDrawing.Logo(
                Draw(LogoArt.MarkArea, density, context => LogoArt.DrawMark(context, _accent, isShaded: true)),
                Draw(SplashDrawing.WordArea, density, context =>
                {
                    LogoArt.DrawWord(context, Brushes.White, _accent);
                    LogoArt.DrawSubtitle(context, _accent);
                }),
                pixels));
        }
    }

    /// <summary>Görüneni <see cref="SplashDrawing"/> çizer; buradaki saydam alan tıklamaların arkadaki ekrana geçmesini önler.</summary>
    public override void Render(DrawingContext context) => context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Skip();
        e.Handled = true;
    }

    private void Prepare()
    {
        if (!_isPrepared)
        {
            _isPrepared = true;
            _visual?.SendHandlerMessage(new SplashDrawing.Landing([.. Uncovering?.Invoke() ?? []]));
        }
    }

    /// <summary>
    /// Logonun parçaları, ekranın gerçek çözünürlüğünde resme çevrilir; her karede yeniden çizilmez. Kenarlar tam piksele denk
    /// getirilir, böylece duran logoda resmin her pikseli ekranın bir pikselidir.
    /// </summary>
    private static SplashDrawing.Picture Draw(Rect area, double density, Action<DrawingContext> draw)
    {
        area = area.Inflate(SplashDrawing.Margin);
        var (left, top) = (Math.Floor(area.X * density), Math.Floor(area.Y * density));
        var size = new PixelSize((int)(Math.Ceiling(area.Right * density) - left), (int)(Math.Ceiling(area.Bottom * density) - top));
        area = new Rect(left / density, top / density, size.Width / density, size.Height / density);
        var picture = new RenderTargetBitmap(size);
        using var context = picture.CreateDrawingContext();
        using var placed = context.PushTransform(Matrix.CreateTranslation(-area.X, -area.Y) * Matrix.CreateScale(density, density));
        draw(context);
        return new(picture, area);
    }
}

/// <summary>
/// Girişin çizimi. Çizim iş parçacığında çalışır; arayüzle yalnız iletiler ve olaylarla konuşur (olaylar çizim iş parçacığından gelir).
/// </summary>
internal sealed class SplashDrawing : CompositionCustomVisualHandler
{
    // Aşamaların başı ve sonu (ms).
    private const double FadeInEnd = 300;
    private const double SpinEnd = 1150;
    private const double RevealStart = 1000;
    private const double RevealEnd = 1700;
    private const double PrepareAt = 1950;
    public const double BurstStart = 2250;

    /// <summary>Dağılan logonun sönme süresi; arkadaki ekran ancak ondan sonra belirir, iki logo üst üste binmez.</summary>
    private const double LogoFade = 320;
    private const double UncoverEnd = 3050;
    private const double End = 3500;

    /// <summary>Siyah örtünün, altındakilerin çizilmesini sağlayan en az saydamlığı (254/255).</summary>
    private const double AlmostOpaque = 254.5 / 255;

    /// <summary>Örtü yalnız bu kadar kare saydam kalır; daha uzun sürünce arkadaki ekranın yazısı karanlıkta seçiliyordu (1.1.2).</summary>
    private const int WarmUpFrames = 3;

    /// <summary>Takılan kare animasyonu atlatmaz; en çok bu kadar ilerler.</summary>
    private const double MaxStep = 50;

    /// <summary>Dağılırken sönen parçacıklar; arkadaki ekranınkilere dönüşenler bunlara eklenir.</summary>
    private const int Columns = 26;
    private const int Rows = 16;

    /// <summary>Resimlerin çevresindeki boşluk: dönen işaretin kenarı tırtıklı görünmez.</summary>
    public const double Margin = 4;

    public static readonly object SkipMessage = new();

    /// <summary>"Mulip" ve "MUSIC LIBRARY" yazılarının yeri.</summary>
    public static readonly Rect WordArea = new(new Point(LogoArt.MarkArea.Right + 6, LogoArt.Lockup.Y), LogoArt.Lockup.BottomRight);

    private readonly TimeProvider _clock;
    private readonly Color _accent;
    private readonly Random _random = new(20261222);
    private Logo? _logo;
    private Flight[]? _flights;
    private long? _last;
    private double _elapsed;
    private int _warmedUp;
    private bool _isPreparing;
    private bool _isUncovered;
    private bool _isFinished;

    public SplashDrawing(TimeProvider clock, Color accent) => (_clock, _accent) = (clock, accent);

    public event Action? Preparing;

    /// <summary>Siyah örtü kalktı; son parçacıklar süzülürken ekran kullanılabilir.</summary>
    public event Action? Uncovered;

    public event Action? Finished;

    public double Elapsed => Volatile.Read(ref _elapsed);

    public static double LogoScale(double width) => Math.Min(620, width * 0.55) / LogoArt.Lockup.Width;

    public override void OnMessage(object message)
    {
        switch (message)
        {
            case Logo logo:
                if (_logo is null)
                {
                    RegisterForNextAnimationFrameUpdate();
                }

                _logo = logo;
                break;
            case Landing landing:
                _flights = CreateFlights(landing.Specks);
                break;
            case var _ when message == SkipMessage:
                Volatile.Write(ref _elapsed, Math.Max(_elapsed, BurstStart));
                break;
        }

        Invalidate();
    }

    public override void OnAnimationFrameUpdate()
    {
        if (_isFinished)
        {
            return;
        }

        var now = _clock.GetTimestamp();
        var elapsed = _elapsed + (_last is { } last ? Math.Min(MaxStep, _clock.GetElapsedTime(last, now).TotalMilliseconds) : 0);
        _last = now;
        if (elapsed >= PrepareAt && !_isPreparing)
        {
            _isPreparing = true;
            Preparing?.Invoke();
        }

        // Arkadaki ekran daha hazır değilse logo beklemede kalır.
        Volatile.Write(ref _elapsed, _flights is null ? Math.Min(elapsed, BurstStart) : elapsed);
        if (_elapsed >= UncoverEnd && !_isUncovered)
        {
            _isUncovered = true;
            Uncovered?.Invoke();
        }

        if (_elapsed >= End)
        {
            _isFinished = true;
            Finished?.Invoke();
        }

        Invalidate();
        RegisterForNextAnimationFrameUpdate();
    }

    public override void OnRender(ImmediateDrawingContext context)
    {
        var size = new Size(EffectiveSize.X, EffectiveSize.Y);
        var cover = 1 - Smooth(Phase(BurstStart + LogoFade, UncoverEnd));
        if (_flights is not null && _elapsed <= BurstStart && _warmedUp < WarmUpFrames)
        {
            _warmedUp++;
            cover = AlmostOpaque;
            WarmUp(context, size);
        }

        if (cover > 0)
        {
            context.FillRectangle(new ImmutableSolidColorBrush(Colors.Black, cover), new Rect(size));
        }

        if (_logo is not { } logo)
        {
            return;
        }

        var centre = new Point(size.Width / 2, size.Height / 2);
        var scale = LogoScale(size.Width);
        DrawLogo(context, logo, size, centre, scale);
        if (_elapsed > BurstStart && _flights is { } flights)
        {
            DrawFlights(context, flights, size, centre, scale);
        }
    }

    /// <summary>
    /// Ekran kartı bir şekli ilk çizişinde hazırlar ve bu sırada takılır; tam opak örtünün altındakini ise hiç çizmez. Logo dağılmadan
    /// önce kıpırdamadan dururken örtü gözle fark edilmeyecek kadar saydamlaşır, parçacıklar ve arkadaki ekran altında bir kez çizilir.
    /// </summary>
    private void WarmUp(ImmediateDrawingContext context, Size size)
    {
        for (var index = 0; index < 60; index++)
        {
            var radius = 0.8 + (index % 10 * 0.35);
            context.DrawEllipse(new ImmutableSolidColorBrush(_accent, index % 2 == 0 ? 1 : 0.5), null, new Point(size.Width * index / 60, size.Height / 2), radius, radius);
        }
    }

    private void DrawLogo(ImmediateDrawingContext context, Logo logo, Size size, Point centre, double scale)
    {
        var opacity = Smooth(Phase(0, FadeInEnd)) * (1 - Smooth(Phase(BurstStart, BurstStart + LogoFade)));
        if (opacity <= 0)
        {
            return;
        }

        // İşaret önce tam ortada durur; yazı çıkarken ikisi birlikte ortalanacak kadar sola kayar.
        var reveal = Smooth(Phase(RevealStart, RevealEnd));
        var middle = LogoArt.MarkCentre.X + ((LogoArt.Lockup.Center.X - LogoArt.MarkCentre.X) * reveal);
        var growth = scale * (0.82 + (0.18 * Smooth(Phase(0, FadeInEnd * 1.6)))) * (1 + (Phase(BurstStart, UncoverEnd) * 0.12));
        var corner = new Point(centre.X - (middle * growth), centre.Y - (LogoArt.MarkCentre.Y * growth));
        if (_elapsed is >= RevealEnd and <= BurstStart)
        {
            // Duran logo ekranın piksellerine oturur; yarım piksel kayması yazıyı bulanıklaştırırdı.
            corner = new Point(Math.Round(corner.X * logo.Pixels) / logo.Pixels, Math.Round(corner.Y * logo.Pixels) / logo.Pixels);
        }

        var place = Matrix.CreateScale(growth, growth) * Matrix.CreateTranslation(corner.X, corner.Y);
        using var faded = context.PushOpacity(opacity, new Rect(size));
        if (reveal > 0)
        {
            // Yazı işaretin sağ kenarından doğar: solunda kalan kısmı görünmez.
            using var placed = context.PushPreTransform(place);
            using var clip = context.PushClip(new Rect(WordArea.X, 0, 2000, 1000));
            context.DrawBitmap(logo.Word.Image, logo.Word.Area.Translate(new Vector((WordArea.X - LogoArt.Lockup.Right) * (1 - reveal), 0)));
        }

        var turn = Matrix.CreateTranslation(-LogoArt.MarkCentre.X, -LogoArt.MarkCentre.Y)
            * Matrix.CreateRotation(Math.Tau * Smooth(Phase(0, SpinEnd)))
            * Matrix.CreateTranslation(LogoArt.MarkCentre.X, LogoArt.MarkCentre.Y);
        using (context.PushPreTransform(turn * place))
        {
            context.DrawBitmap(logo.Mark.Image, logo.Mark.Area);
        }
    }

    /// <summary>
    /// Logonun üstünden çıkan parçacıklar bütün pencereye yayılır. Hedefleri bir ızgaranın gözlerindedir: her köşeye giden olur,
    /// hiçbir yerde yığılmaz. Arkadaki ekranın parçacıkları da aynı yerden çıkıp kendi yerlerine oturur.
    /// </summary>
    private Flight[] CreateFlights(IReadOnlyList<Speck> landing)
    {
        var flights = new List<Flight>(landing.Count + (Columns * Rows));
        foreach (var speck in landing)
        {
            flights.Add(Create(speck.Place, isRelative: false, speck.Radius, speck.Color, speck.Opacity, 0.9 + (_random.NextDouble() * 0.1)));
        }

        for (var index = 0; index < Columns * Rows; index++)
        {
            // Izgara pencereden biraz taşar; bazıları kenardan dışarı uçar.
            var target = new Point(
                (((index % Columns) + _random.NextDouble()) / Columns * 1.16) - 0.08,
                (((index / Columns) + _random.NextDouble()) / Rows * 1.16) - 0.08);
            flights.Add(Create(target, isRelative: true, radius: 0.8, default, opacity: 0, 0.45 + (_random.NextDouble() * 0.5)));
        }

        return [.. flights];

        Flight Create(Point target, bool isRelative, double radius, Color color, double opacity, double duration) => new(
            new Point(_random.NextDouble() - 0.5, _random.NextDouble() - 0.5), target, isRelative,
            1 + (Math.Pow(_random.NextDouble(), 2) * 3.2), radius,
            _random.NextDouble() < 0.55 ? _accent : Colors.White, color, opacity, duration, (_random.NextDouble() - 0.5) * 0.22);
    }

    private void DrawFlights(ImmediateDrawingContext context, Flight[] flights, Size size, Point centre, double scale)
    {
        var appear = Math.Min(1, (_elapsed - BurstStart) / 80);
        var time = Phase(BurstStart, End);
        foreach (var flight in flights)
        {
            var progress = Math.Min(1, time / flight.Duration);
            var travel = 1 - Math.Pow(1 - progress, 4);
            var start = centre + new Point(flight.Start.X * LogoArt.Lockup.Width * scale, flight.Start.Y * LogoArt.Lockup.Height * scale);
            var target = flight.IsRelative ? new Point(flight.Target.X * size.Width, flight.Target.Y * size.Height) : flight.Target;
            var way = target - start;

            // Yol hafif kavislidir; hepsi aynı anda dümdüz gitmez.
            var bend = Math.Sin(travel * Math.PI) * flight.Bend;
            var place = start + (way * travel) + new Point(-way.Y * bend, way.X * bend);
            var turning = Smooth(Math.Clamp((progress - 0.35) / 0.65, 0, 1));
            var opacity = appear * (1 + ((flight.EndOpacity - 1) * turning));
            if (opacity < 0.01)
            {
                continue;
            }

            var color = flight.IsRelative ? flight.StartColor : Mix(flight.StartColor, flight.EndColor, turning);
            var radius = flight.StartRadius + ((flight.EndRadius - flight.StartRadius) * turning);
            context.DrawEllipse(new ImmutableSolidColorBrush(color, opacity), null, place, radius, radius);
        }
    }

    private double Phase(double start, double end) => Math.Clamp((_elapsed - start) / (end - start), 0, 1);

    /// <summary>Yumuşak başlayıp yumuşak biter.</summary>
    private static double Smooth(double value) => value * value * value * ((value * ((value * 6) - 15)) + 10);

    private static Color Mix(Color from, Color to, double amount) => Color.FromRgb(
        (byte)(from.R + ((to.R - from.R) * amount)),
        (byte)(from.G + ((to.G - from.G) * amount)),
        (byte)(from.B + ((to.B - from.B) * amount)));

    /// <summary>Logonun çizilmiş parçaları.</summary>
    /// <param name="Pixels">Ekranın ölçeği: arayüzün bir birimine düşen piksel.</param>
    public sealed record Logo(Picture Mark, Picture Word, double Pixels);

    /// <param name="Area">Resmin, logonun kendi ölçülerindeki yeri.</param>
    public sealed record Picture(Bitmap Image, Rect Area);

    /// <summary>Arkadaki ekranın hazır olduğunu ve parçacıklarının yerini bildirir.</summary>
    public sealed record Landing(IReadOnlyList<Speck> Specks);

    /// <param name="Start">Logonun üstündeki çıkış yeri; ortası 0, kenarları ±0,5.</param>
    /// <param name="IsRelative">Hedef pencerenin oranıdır; değilse pencere içinde bir noktadır.</param>
    /// <param name="Duration">Yolculuğun, dağılma süresine oranı.</param>
    private readonly record struct Flight(
        Point Start, Point Target, bool IsRelative, double StartRadius, double EndRadius, Color StartColor, Color EndColor, double EndOpacity,
        double Duration, double Bend);
}
