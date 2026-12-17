using ATL;

namespace Mulip.Infrastructure.Media;

/// <summary>
/// ATL etiket kütüphanesinin bütün uygulama için geçerli ayarları. Okuyan ve yazan sınıflar aynı ayarı görsün diye tek
/// yerde tutulur; ikisi de kullanmadan önce <see cref="Apply"/> çağırır.
/// </summary>
internal static class AtlDefaults
{
    private static readonly Lazy<bool> Applied = new(() =>
    {
        // Başlık yoksa dosya adını kullanma kuralı Mulip'te uygulanır; ATL kendiliğinden doldurmasın.
        Settings.UseFileNameWhenNoTitle = false;

        // Kapak çerçevesine isteğe bağlı "veri uzunluğu" bilgisi yazılmaz: Windows Gezgini bu bilgiyi taşıyan MP3 ve WAV
        // kapağını göstermiyor. Bilgi zorunlu değildir; başka oynatıcılar onsuz da okur.
        Settings.ID3v2_writePictureDataLengthIndicator = false;
        return true;
    });

    public static void Apply() => _ = Applied.Value;
}
