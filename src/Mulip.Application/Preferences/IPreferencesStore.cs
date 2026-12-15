using Mulip.Core.Preferences;

namespace Mulip.Application.Preferences;

public enum PreferencesLoadStatus
{
    Loaded,
    NotFound,

    /// <summary>Dosya bozuktu; kopyası saklandı ve varsayılanlar kullanılıyor.</summary>
    CorruptFilePreserved,

    /// <summary>Dosya okunamadı veya daha yeni bir sürüme ait; üzerine yazılmamalıdır.</summary>
    Unavailable,
}

public sealed record PreferencesLoadResult(AppPreferences Preferences, PreferencesLoadStatus Status);

public interface IPreferencesStore
{
    Task<PreferencesLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    /// <exception cref="IOException">Dosya yazılamadı.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yok.</exception>
    Task SaveAsync(AppPreferences preferences, CancellationToken cancellationToken = default);
}
