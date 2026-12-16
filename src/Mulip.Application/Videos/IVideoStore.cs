using Mulip.Core.Library;

namespace Mulip.Application.Videos;

/// <summary>
/// Çalışma alanının video ve Canvas dosyaları (MP4). Gerçek hesaplarda, şifreli büyük medya biçimi incelenene kadar
/// yoktur; böylece şifresiz video yazılamaz.
/// </summary>
public interface IVideoStore
{
    long AvailableBytes { get; }

    /// <summary>Dönüştürme için benzersiz geçici dosya yolu.</summary>
    string CreateWorkFile();

    /// <summary>Hazır dosyayı kalıcı yerine taşır.</summary>
    /// <exception cref="IOException">Taşınamadı.</exception>
    void Commit(string workFile, ManagedFileKind kind, Guid id);

    string PathOf(ManagedFileKind kind, Guid id);

    /// <returns>Dosya artık yoksa <c>true</c>.</returns>
    bool Delete(ManagedFileKind kind, Guid id);

    IReadOnlyList<Guid> List(ManagedFileKind kind);

    /// <summary>Önceki çalışmadan kalan geçici dosyaları siler.</summary>
    void ClearWorkFiles();
}
