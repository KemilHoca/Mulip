using Mulip.Core.Library;

namespace Mulip.Application.Library;

public enum LibraryLoadStatus
{
    Loaded,
    NotFound,
    Corrupt,

    /// <summary>Dosyayı daha yeni bir Mulip sürümü yazmış; bu sürüm üzerine yazmamalıdır.</summary>
    NewerVersion,

    /// <summary>Dosya var ama okunamadı (izin, kilit, disk).</summary>
    Unavailable,
}

public sealed record LibraryLoadResult(LibraryLoadStatus Status, LibraryData Data);

/// <summary>Kütüphanenin kalıcı deposu. Bugün düz JSON; hesap aşamasında aynı sözleşmeyi şifreli depo uygulayacak.</summary>
public interface ILibraryRepository
{
    Task<LibraryLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    /// <exception cref="LibraryChangedOutsideException">Dosya son okumadan sonra başka bir yerden değiştirildi.</exception>
    /// <exception cref="IOException">Dosya yazılamadı; önceki dosya korunur.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yok.</exception>
    Task SaveAsync(LibraryData data, CancellationToken cancellationToken = default);

    /// <summary>Son kayıttan bir önceki sağlam sürüm; yoksa <c>null</c>.</summary>
    Task<LibraryData?> LoadPreviousAsync(CancellationToken cancellationToken = default);

    /// <summary>Bozuk dosyanın kopyasını sakladıktan sonra yerine verilen kütüphaneyi yazar.</summary>
    Task ReplaceCorruptAsync(LibraryData data, CancellationToken cancellationToken = default);
}

public sealed class LibraryChangedOutsideException() : IOException("Kütüphane dosyası uygulama dışında değişti.");
