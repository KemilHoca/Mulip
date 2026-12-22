using Avalonia;
using Avalonia.Media;

namespace Mulip.Desktop.Views;

/// <summary>
/// Mulip logosunun çizgileri. Ölçüler <c>docs/logolar</c> klasöründeki tasarımdan alındı (yazılı görsel 1344×756, işaret kendi
/// 1932 birimlik alanında); harfler bir yazı tipinden değil, tasarımın kendisindendir. Simge dosyalarını üreten
/// <c>tools/app-icon/Generate.cs</c> aynı işareti kullanır; biri değişirse öteki de değişmelidir.
/// </summary>
public static class LogoArt
{
    /// <summary>İşaret ile yazının birlikte kapladığı alan.</summary>
    public static readonly Rect Lockup = new(202.6, 218.2, 939.5, 319.4);

    /// <summary>İşaretin <see cref="Lockup"/> içindeki yeri.</summary>
    public static readonly Rect MarkArea = new(202.6, 218.2, 332.2, 319.4);

    /// <summary>
    /// Alt yazı yokken "Mulip" bu kadar aşağı iner; büyük harflerin ortası (tepe 283,4, taban 434,8) işaretin ortasıyla aynı hizaya gelir.
    /// </summary>
    public static readonly double WordDropWithoutSubtitle = MarkArea.Center.Y - ((283.4 + 434.8) / 2);

    /// <summary>İşaretin döndüğü nokta; üç kolu bu noktanın çevresinde eşittir.</summary>
    public static readonly Point MarkCentre = new(371.3, 396.9);

    /// <summary>İşaret bu yükseklikte (piksel) ve altında gölgesiz çizilir; küçükte gölge leke gibi görünür.</summary>
    public const double ShadeAbove = 32;

    private static readonly Point Pivot = new(969.7, 1028.7);

    private static readonly Matrix MarkPlace = Matrix.CreateScale(0.30315, 0.30315) * Matrix.CreateTranslation(77.329, 85.082);

    private static readonly Geometry Loop = Geometry.Parse("M746.5,760 L746.5,745 A241.5,241.5 0 0 1 1229.5,745 L1229.5,890");

    private static readonly Geometry LoopEnd = Geometry.Parse("M1167,690 L1292,690 L1292,888 L1167,814 Z");

    private static readonly LinearGradientBrush Shade = new()
    {
        StartPoint = new RelativePoint(1297, 708.8, RelativeUnit.Absolute),
        EndPoint = new RelativePoint(1241, 848, RelativeUnit.Absolute),
        GradientStops = [new(Color.FromArgb(0, 4, 12, 54), 0.3), new(Color.FromArgb(150, 4, 12, 54), 1)],
    };

    /// <summary>Üç kalın kenar ve köşeleri; ortasındaki oynat üçgeni boştur.</summary>
    private static readonly Geometry Body = CreateBody();

    private static readonly Geometry WordLetters = Geometry.Parse(
        "M602.4,283.4 H623.8 L680.7,369.3 L738.1,283.4 H759.55 V434.8 H729.3 V348.1 L685.7,412.3 H675.5 L632.1,347.7 V434.8 H602.4 Z "
        + "M787,323 H816 V388.2 A22.05,22.3 0 0 0 860.1,388.2 V323 H889.2 V391.6 A51.1,45.9 0 0 1 787,391.6 Z "
        + "M914,279.1 H942.95 V434.8 H914 Z M969.6,323 H998.7 V434.75 H969.6 Z");

    private static readonly Geometry WordP = new CombinedGeometry(
        GeometryCombineMode.Exclude,
        new CombinedGeometry(
            GeometryCombineMode.Union,
            new EllipseGeometry(new Rect(1033.1, 319.7, 108.8, 117.6)),
            new RectangleGeometry(new Rect(1024.1, 323, 28.65, 156.5))),
        new EllipseGeometry(new Rect(1052.1, 346.9, 60.2, 64)));

    private static readonly Geometry WordDot = new EllipseGeometry(new Rect(966.4, 275.6, 35.5, 34.9));

    private static readonly Geometry SubtitleLetters = Geometry.Parse(
        "M602.35,462.75 H605.65 L617.1,479.8 L628.55,462.75 H631.9 V491.95 H627.1 V473 L618,487.1 H616.2 L607.1,473 V491.95 H602.35 Z "
        + "M712.95,462.75 H717.75 V491.95 H712.95 Z M788.25,462.75 H793.05 V487.35 H808.15 V491.95 H788.25 Z M820,462.75 H824.9 V491.95 H820 Z "
        + "M839.3,462.7 H850 C856,462.7 859.4,465.4 859.4,469.6 C859.4,472.6 857.8,474.7 855.6,475.8 C859.2,476.9 861.2,479.7 861.2,483.3 "
        + "C861.2,488.8 857,491.95 850.8,491.95 H839.3 Z M844.2,467 V474.3 H849.8 C852.8,474.3 854.5,473 854.5,470.6 C854.5,468.3 852.8,467 849.8,467 Z "
        + "M844.2,478.6 V487.7 H850.3 C854,487.7 856.1,486 856.1,483.1 C856.1,480.3 854,478.6 850.3,478.6 Z "
        + "M915.7,462.7 H919.5 L931,491.95 H926 L923.1,484.75 H912.1 L909.2,491.95 H904.3 Z M917.5,470.6 L913.5,480.7 H921.5 Z "
        + "M972.3,462.7 H977.5 L984.45,475.9 L991.3,462.7 H996.8 L986.85,480.5 V491.95 H982.1 V480.4 Z");

    /// <summary>LIBRARY'nin R harfi; ikincisi aynı harfin sağa kaymış hâlidir.</summary>
    private static readonly Geometry SubtitleR = Geometry.Parse(
        "M874.1,462.7 H883.6 C890.2,462.7 894.1,466.3 894.1,471.7 C894.1,476 891.7,479.1 887.7,480 L895.6,491.95 H890.1 L882.6,480.6 H878.9 V491.95 H874.1 Z "
        + "M878.9,467 V476.2 H883.4 C887.1,476.2 889.2,474.6 889.2,471.6 C889.2,468.7 887.1,467 883.4,467 Z");

    /// <summary>U, S ve C eşit kalınlıkta çizgidir.</summary>
    private static readonly Geometry SubtitleCurves = Geometry.Parse(
        "M648.45,462.7 V480.9 A8.62,9.1 0 0 0 665.7,480.9 V462.7 "
        + "M698.2,467.8 C696,465.4 693,464.4 690.3,464.4 C686.6,464.4 684.1,466.6 684.1,470 C684.1,473.9 687,475.5 690.2,477 "
        + "C694,478.7 697.8,480.2 697.8,484 C697.8,487.9 694.6,490.2 690.3,490.2 C686.6,490.2 683.5,488.3 681.3,485.1 "
        + "M755.9,469.3 A12.8,12.8 0 1 0 755.9,485.2");

    /// <summary>İşareti tasarımdaki yerine çizer; <paramref name="angle"/> derece kadar kendi çevresinde döndürür.</summary>
    public static void DrawMark(DrawingContext context, IBrush accent, bool isShaded, double angle = 0)
    {
        using var placed = context.PushTransform(Turn(angle) * MarkPlace);
        var pen = new Pen(accent, 125);
        ForEachArm(context, () => context.DrawGeometry(null, pen, Loop));
        if (isShaded)
        {
            ForEachArm(context, () => context.DrawGeometry(Shade, null, LoopEnd));
        }

        context.DrawGeometry(accent, null, Body);
    }

    /// <summary>"Mulip" yazısı; i harfinin noktası vurgu rengindedir.</summary>
    public static void DrawWord(DrawingContext context, IBrush ink, IBrush accent)
    {
        context.DrawGeometry(ink, null, WordLetters);
        context.DrawGeometry(ink, null, WordP);
        context.DrawGeometry(accent, null, WordDot);
    }

    /// <summary>"MUSIC LIBRARY" alt yazısı.</summary>
    public static void DrawSubtitle(DrawingContext context, IBrush accent)
    {
        context.DrawGeometry(accent, null, SubtitleLetters);
        context.DrawGeometry(accent, null, SubtitleR);
        using (context.PushTransform(Matrix.CreateTranslation(68.25, 0)))
        {
            context.DrawGeometry(accent, null, SubtitleR);
        }

        context.DrawGeometry(null, new Pen(accent, 4.75), SubtitleCurves);
    }

    private static void ForEachArm(DrawingContext context, Action draw)
    {
        foreach (var angle in (double[])[0, 120, 240])
        {
            using var turned = context.PushTransform(Turn(angle));
            draw();
        }
    }

    private static Matrix Turn(double angle) =>
        Matrix.CreateTranslation(-Pivot.X, -Pivot.Y) * Matrix.CreateRotation(Matrix.ToRadians(angle)) * Matrix.CreateTranslation(Pivot.X, Pivot.Y);

    private static Geometry CreateBody()
    {
        Geometry? body = null;
        foreach (var angle in (double[])[0, 120, 240])
        {
            Add(new RectangleGeometry(new Rect(684, 745, 154, 441)) { Transform = new MatrixTransform(Turn(angle)) });
            var corner = new Point(900, 836).Transform(Turn(angle));
            Add(new EllipseGeometry(new Rect(corner.X - 153.7, corner.Y - 153.7, 307.4, 307.4)));
        }

        // Oynat üçgeni: köşeleri 29 birim yuvarlak.
        var triangle = Geometry.Parse("M1175.1,1028.7 L867,850.8 L867,1206.6 Z");
        var hole = new CombinedGeometry(
            GeometryCombineMode.Union, triangle, triangle.GetWidenedGeometry(new Pen(Brushes.Black, 58, lineJoin: PenLineJoin.Round)));
        return new CombinedGeometry(GeometryCombineMode.Exclude, body, hole);

        void Add(Geometry part) => body = body is null ? part : new CombinedGeometry(GeometryCombineMode.Union, body, part);
    }
}
