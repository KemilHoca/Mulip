namespace Mulip.Application.Playback;

public enum MediaCommand
{
    Play,
    Pause,
    Next,
    Previous,
}

/// <summary>İşletim sisteminin medya kutusunda görünecek şarkı.</summary>
public sealed record MediaDisplay(
    string Title, string Artist, string? ArtworkPath, bool IsPlaying, bool HasNext, TimeSpan Position, TimeSpan Duration);

/// <summary>
/// Klavye medya tuşları, kulaklık/Bluetooth düğmeleri ve sistemin medya kutusu. Olaylar başka iş parçacığından gelebilir.
/// </summary>
public interface ISystemMediaControls
{
    event EventHandler<MediaCommand>? CommandReceived;

    event EventHandler<TimeSpan>? SeekRequested;

    /// <param name="window">Ana pencerenin işletim sistemi tutamacı.</param>
    void Attach(nint window);

    /// <param name="display">Boşsa Mulip medya kutusundan kalkar; kilitli hesabın şarkısı görünmez.</param>
    void Show(MediaDisplay? display);
}

public interface IPowerEvents
{
    /// <summary>Bilgisayar uyku veya hazırda bekletme durumuna geçiyor. Başka iş parçacığından gelebilir.</summary>
    event EventHandler? Suspending;
}

/// <summary>Aynı kullanıcı için tek Mulip penceresi. İkinci açılış, çalışan pencereyi öne getirir.</summary>
public interface ISingleInstance : IDisposable
{
    /// <summary>Bu süreç ilk açılan mı? Değilse çalışan pencereye haber verilmiştir ve süreç kapanmalıdır.</summary>
    bool IsFirst { get; }

    /// <summary>İkinci bir açılış denendi. Başka iş parçacığından gelir.</summary>
    event EventHandler? ActivationRequested;
}
