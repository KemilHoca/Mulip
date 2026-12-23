namespace Mulip.Infrastructure.Audio;

/// <summary>Bir MP3 karesinin başlığı (ISO/IEC 11172-3 ve 13818-3, Layer III).</summary>
/// <param name="Frames">Karenin her kanalda taşıdığı örnek sayısı.</param>
/// <param name="Size">Karenin bayt olarak boyu.</param>
/// <param name="SideSize">Başlıktan sonra gelen yan bilginin boyu; uzunluk etiketi (Xing) bunun arkasındadır.</param>
internal readonly record struct Mp3Header(int SampleRate, int Channels, int Frames, int Size, int SideSize)
{
    public const int Length = 4;

    /// <returns>Başlık geçerli bir MP3 karesi değilse <c>null</c>.</returns>
    public static Mp3Header? Read(ReadOnlySpan<byte> header)
    {
        // 11 bit eşitleme işareti, 2 bit MPEG sürümü (01 ayrılmış), 2 bit katman (01 = Layer III).
        if (header.Length < Length || header[0] != 0xFF || (header[1] & 0xE0) != 0xE0 || ((header[1] >> 1) & 0x03) != 1)
        {
            return null;
        }

        var (version, bitRateIndex, rateIndex) = ((header[1] >> 3) & 0x03, header[2] >> 4, (header[2] >> 2) & 0x03);

        // Bit hızı 0 "serbest" demektir; kare boyu başlıktan bilinemez.
        if (version == 1 || rateIndex == 3 || bitRateIndex is 0 or 15)
        {
            return null;
        }

        ReadOnlySpan<int> sampleRates = [44100, 48000, 32000];
        ReadOnlySpan<int> first = [32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320];
        ReadOnlySpan<int> second = [8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];
        var isFirst = version == 3;
        var sampleRate = sampleRates[rateIndex] / (isFirst ? 1 : version == 2 ? 2 : 4);
        var frames = isFirst ? 1152 : 576;
        var bitRate = (isFirst ? first : second)[bitRateIndex - 1] * 1000;
        var channels = (header[3] >> 6) == 3 ? 1 : 2;
        var sideSize = (isFirst, channels) switch { (true, 2) => 32, (true, _) or (false, 2) => 17, _ => 9 };
        return new(sampleRate, channels, frames, (frames / 8 * bitRate / sampleRate) + ((header[2] >> 1) & 1), sideSize);
    }
}
