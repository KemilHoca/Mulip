using Mulip.Application.Videos;

namespace Mulip.Tests.Shared;

/// <summary>Zamanı test ilerletir; kare olarak renk geçişi verir. Ses çıkarmaz ve süreç başlatmaz.</summary>
internal sealed class FakeVideoPlayer(VideoRequest request, int width, int height) : IVideoPlayer
{
    private long _version = 1;

    public VideoRequest Request { get; } = request;

    public int FrameWidth { get; } = width;

    public int FrameHeight { get; } = height;

    public VideoPlayerState State { get; set; } = VideoPlayerState.Paused;

    public TimeSpan Position { get; private set; }

    public (int Volume, bool IsMuted) Sound { get; private set; }

    public bool IsDisposed { get; private set; }

    public void Play() => State = VideoPlayerState.Playing;

    public void Pause() => State = VideoPlayerState.Paused;

    public void Seek(TimeSpan position) => (Position, _version) = (position, _version + 1);

    public void SetVolume(int volume, bool isMuted) => Sound = (volume, isMuted);

    public bool Update() => true;

    public void Advance(TimeSpan time)
    {
        if (State == VideoPlayerState.Playing)
        {
            (Position, _version) = (Position + time, _version + 1);
        }
    }

    public bool TryCopyFrame(Span<byte> target, int stride, ref long shown)
    {
        if (shown == _version)
        {
            return false;
        }

        shown = _version;
        for (var y = 0; y < FrameHeight; y++)
        {
            for (var x = 0; x < FrameWidth; x++)
            {
                var pixel = target.Slice((y * stride) + (x * 4), 4);
                (pixel[0], pixel[1], pixel[2], pixel[3]) = ((byte)(x * 255 / FrameWidth), (byte)(y * 200 / FrameHeight), 120, 255);
            }
        }

        return true;
    }

    public void Dispose() => IsDisposed = true;
}

internal sealed class FakeVideoPlayerFactory : IVideoPlayerFactory
{
    public List<FakeVideoPlayer> Opened { get; } = [];

    public IVideoPlayer Open(VideoRequest request, int maxWidth, int maxHeight)
    {
        var (width, height) = request.Info.FitInto(maxWidth, maxHeight);
        var player = new FakeVideoPlayer(request, width, height);
        Opened.Add(player);
        return player;
    }
}
