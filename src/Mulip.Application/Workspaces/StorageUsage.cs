namespace Mulip.Application.Workspaces;

/// <summary>Açık veri alanının diskte kapladığı yer, bayt olarak. Diskten ölçülür, hiçbir yere kaydedilmez.</summary>
/// <param name="Images">Kapaklar, sanatçı görselleri ve profil fotoğrafı.</param>
/// <param name="Videos">Videolar ve Canvas'lar.</param>
/// <param name="Other">Kütüphane kaydı, sözler, dinleme geçmişi, ayarlar ve geçici dosyalar.</param>
public sealed record StorageUsage(long Songs, long Videos, long Images, long Other)
{
    public long Total => Songs + Videos + Images + Other;
}
