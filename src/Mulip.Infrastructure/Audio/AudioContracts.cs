namespace Mulip.Infrastructure.Audio;

/// <summary>Müzik dosyasını örneklere çözer. Kitaplığa özgü kod yalnız bu iki sözleşmenin arkasındadır.</summary>
internal interface IAudioDecoder : IDisposable
{
    int SampleRate { get; }

    int Channels { get; }

    long LengthFrames { get; }

    /// <returns>Okunan kare sayısı; parça bittiyse 0.</returns>
    int Read(Span<float> interleaved);

    bool Seek(long frame);
}

internal interface IAudioDecoderFactory
{
    /// <exception cref="InvalidDataException">Akış Mulip'in sakladığı biçimlerden (FLAC, MP3, AAC) değil veya okunamıyor.</exception>
    IAudioDecoder Open(Stream stream);
}

/// <summary>Stereo, <see cref="AudioFormatInfo.SampleRate"/> hızında ses üreten kaynak.</summary>
internal interface IAudioSource
{
    /// <summary>Ses iş parçacığında çağrılır; beklemez ve hata fırlatmaz.</summary>
    void Render(Span<float> stereo);
}

internal interface IAudioOutput : IDisposable
{
    /// <exception cref="IOException">Ses aygıtı açılamadı.</exception>
    void Start(IAudioSource source);

    void Stop();

    /// <summary>Çıkış açıkken kullanılan aygıt hâlâ var ve ses istiyor mu? Beklemeden yanıtlar; kaybolan aygıt bir sonraki soruda bildirilebilir.</summary>
    bool IsHealthy();
}

internal static class AudioFormatInfo
{
    public const int SampleRate = 48000;
    public const int Channels = 2;

    public static int ToFrames(TimeSpan time) => (int)Math.Round(time.TotalSeconds * SampleRate);

    public static TimeSpan ToTime(long frames) => TimeSpan.FromSeconds((double)frames / SampleRate);
}
