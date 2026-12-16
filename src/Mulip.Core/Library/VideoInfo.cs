namespace Mulip.Core.Library;

/// <summary>Mulip'in sakladığı MP4'ün teknik bilgisi; oynatıcı dosyayı yeniden incelemeden açar.</summary>
public sealed record VideoInfo(int Width, int Height, double FrameRate, bool HasAudio, TimeSpan Duration, long SizeBytes)
{
    /// <summary>En boy oranını koruyarak sınıra sığdırır; büyütmez. Kenarlar çift sayıdır.</summary>
    public (int Width, int Height) FitInto(int maxWidth, int maxHeight)
    {
        var scale = Math.Min(1, Math.Min((double)maxWidth / Width, (double)maxHeight / Height));
        return (Even(Width * scale), Even(Height * scale));

        static int Even(double value) => Math.Max(2, (int)Math.Round(value / 2) * 2);
    }

    public bool IsValid() => Width is > 0 and <= 16384 && Height is > 0 and <= 16384
        && FrameRate is > 0 and <= 240 && Duration > TimeSpan.Zero;
}
