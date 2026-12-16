using Mulip.Application.Videos;

namespace Mulip.Desktop.Services;

/// <summary>
/// Açık video. Onu gösteren yüzey değişse de (uygulama içi, tam ekran, küçük pencere) aynı nesne sürer; video baştan
/// başlamaz.
/// </summary>
public sealed class VideoSession(IVideoPlayer player) : IDisposable
{
    private bool _isDisposed;

    public int Width => player.FrameWidth;

    public int Height => player.FrameHeight;

    public VideoPlayerState State => _isDisposed ? VideoPlayerState.Paused : player.State;

    public TimeSpan Position => player.Position;

    /// <summary>Oynat, duraklat veya atla; yüzey yeni kareyi beklemeye başlar.</summary>
    public event EventHandler? Changed;

    public void Play() => Change(player.Play);

    public void Pause() => Change(player.Pause);

    public void Seek(TimeSpan position) => Change(() => player.Seek(position));

    public void SetVolume(int volume, bool isMuted) => player.SetVolume(volume, isMuted);

    /// <returns>Ses aygıtı kaybolduysa <c>false</c>.</returns>
    public bool Update() => _isDisposed || player.Update();

    public bool TryCopyFrame(Span<byte> target, int stride, ref long shown) =>
        !_isDisposed && player.TryCopyFrame(target, stride, ref shown);

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            player.Dispose();
        }
    }

    private void Change(Action action)
    {
        if (!_isDisposed)
        {
            action();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
