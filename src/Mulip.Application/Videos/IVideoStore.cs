using Mulip.Application.Import;
using Mulip.Core.Library;

namespace Mulip.Application.Videos;

/// <summary>
/// Çalışma alanının video ve Canvas dosyaları (MP4). Şifreli hesapta diske hiçbir zaman şifresiz yazılmaz.
/// </summary>
public interface IVideoStore
{
    long AvailableBytes { get; }

    /// <summary>Kaydederken diskte aynı anda kaç kopya durur? Şifreli hesapta geçici içerik yeniden şifrelenerek kopyalanır.</summary>
    int CopiesWhileSaving => 1;

    /// <summary>Dönüştürme için yeni bir geçici içerik.</summary>
    IMediaWork CreateWork();

    /// <summary>Hazır içeriği kalıcı yerine koyar. Uzun sürebilir; arayüz iş parçacığından çağrılmaz.</summary>
    /// <exception cref="IOException">Yazılamadı.</exception>
    void Commit(IMediaWork work, ManagedFileKind kind, Guid id);

    /// <returns>Dosya yoksa <c>null</c>.</returns>
    MediaInput? Find(ManagedFileKind kind, Guid id);

    /// <returns>Dosya artık yoksa <c>true</c>.</returns>
    bool Delete(ManagedFileKind kind, Guid id);

    IReadOnlyList<Guid> List(ManagedFileKind kind);

    /// <summary>Önceki çalışmadan kalan geçici dosyaları siler.</summary>
    void ClearWorkFiles();
}
