using Mulip.Application.Diagnostics;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;

namespace Mulip.Application.Preferences;

public enum PreferencesProblem
{
    None,
    CorruptFilePreserved,
    Unavailable,
    SaveFailed,
}

/// <summary>Etkin tercihleri tutar, değişiklikleri duyurur ve kalıcı olarak kaydeder.</summary>
public sealed class PreferencesService(IPreferencesStore store, TimeProvider clock)
{
    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private bool _canSave = true;

    public AppPreferences Current { get; private set; } = AppPreferences.Default;

    public PreferencesProblem Problem { get; private set; }

    public event EventHandler? Changed;

    public event EventHandler? ProblemChanged;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var result = await store.LoadAsync(cancellationToken);
        Current = WithNewDefaults(result.Preferences);
        _canSave = result.Status != PreferencesLoadStatus.Unavailable;
        SetProblem(result.Status switch
        {
            PreferencesLoadStatus.CorruptFilePreserved => PreferencesProblem.CorruptFilePreserved,
            PreferencesLoadStatus.Unavailable => PreferencesProblem.Unavailable,
            _ => PreferencesProblem.None,
        });
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Değişikliği hemen uygular, sonra kaydeder. Kayıt başarısız olursa değişiklik bu oturumda
    /// geçerli kalır ve <see cref="Problem"/> üzerinden bildirilir.
    /// </summary>
    public async Task UpdateAsync(Func<AppPreferences, AppPreferences> change)
    {
        var updated = change(Current);
        if (updated == Current)
        {
            return;
        }

        Current = SettingFields.Stamp(Current, updated, clock.GetUtcNow());
        Changed?.Invoke(this, EventArgs.Empty);

        if (!_canSave)
        {
            return;
        }

        // Olaylar arayüzü güncellediği için burada çağıranın iş parçacığına geri dönülür.
        await _saveLock.WaitAsync();
        try
        {
            // Arka arkaya gelen değişikliklerde her zaman en güncel durum yazılır.
            await store.SaveAsync(Current);
            if (Problem == PreferencesProblem.SaveFailed)
            {
                SetProblem(PreferencesProblem.None);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("settings-save", exception);
            SetProblem(PreferencesProblem.SaveFailed);
        }
        finally
        {
            _saveLock.Release();
        }
    }

    /// <summary>
    /// Tepsiye küçültme eskiden kapalı, ses düzeyi eşitleme (1.1.1'den önce) açık başlıyordu ve dosyaya öyle yazıldı. Değişme
    /// zamanı yoksa bunu kullanıcı seçmemiştir ve yeni varsayılan geçerli olur; kullanıcının seçtiği ayar olduğu gibi kalır.
    /// </summary>
    private static AppPreferences WithNewDefaults(AppPreferences preferences)
    {
        if (!IsChosen(nameof(AppPreferences.ClosesToTray)))
        {
            preferences = preferences with { ClosesToTray = true };
        }

        return IsChosen($"{nameof(AppPreferences.Audio)}.{nameof(AudioSettings.Normalization)}") ? preferences
            : preferences with { Audio = preferences.Audio with { Normalization = AudioSettings.Default.Normalization } };

        bool IsChosen(string setting) => preferences.ChangedAt?.ContainsKey(setting) == true;
    }

    private void SetProblem(PreferencesProblem problem)
    {
        if (Problem == problem)
        {
            return;
        }

        Problem = problem;
        ProblemChanged?.Invoke(this, EventArgs.Empty);
    }
}
