using System.Text.Json;
using Mulip.Application.Integrity;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

internal sealed class EncryptedPreferencesStore(AccountVault vault) : IPreferencesStore
{
    public async Task<PreferencesLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await vault.ReadAsync(VaultDocuments.Settings, cancellationToken).ConfigureAwait(false);
            return content is null
                ? new(AppPreferences.Default, PreferencesLoadStatus.NotFound)
                : new(VaultDocument<AppPreferences>.Parse(content), PreferencesLoadStatus.Loaded);
        }
        catch (Exception exception) when (exception is VaultDamagedException or JsonException)
        {
            return await PreserveAsync().ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is NewerFormatException or IOException or UnauthorizedAccessException)
        {
            return new(AppPreferences.Default, PreferencesLoadStatus.Unavailable);
        }
    }

    public Task SaveAsync(AppPreferences preferences, CancellationToken cancellationToken = default) => vault.CommitAsync(
        new Dictionary<string, byte[]> { [VaultDocuments.Settings] = VaultDocument<AppPreferences>.Serialize(preferences) },
        cancellationToken: cancellationToken);

    private async Task<PreferencesLoadResult> PreserveAsync()
    {
        try
        {
            await vault.PreserveDamagedAsync().ConfigureAwait(false);
            return new(AppPreferences.Default, PreferencesLoadStatus.CorruptFilePreserved);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new(AppPreferences.Default, PreferencesLoadStatus.Unavailable);
        }
    }
}

/// <summary>Oynatma durumu kişisel dinleme bilgisidir; hesapta şifreli saklanır. Okunamazsa kuyruk boş başlar.</summary>
internal sealed class EncryptedPlaybackStateStore(AccountVault vault) : IPlaybackStateStore
{
    public async Task<PlaybackState> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await vault.ReadAsync(VaultDocuments.Playback, cancellationToken).ConfigureAwait(false);
            return content is not null && VaultDocument<PlaybackState>.Parse(content) is var state && state.IsValid()
                ? state
                : PlaybackState.Default;
        }
        catch (Exception exception) when (exception
            is VaultDamagedException or JsonException or NewerFormatException or IOException or UnauthorizedAccessException)
        {
            return PlaybackState.Default;
        }
    }

    public Task SaveAsync(PlaybackState state, CancellationToken cancellationToken = default) => vault.CommitAsync(
        new Dictionary<string, byte[]> { [VaultDocuments.Playback] = VaultDocument<PlaybackState>.Serialize(state) },
        cancellationToken: cancellationToken);
}

internal sealed class EncryptedIntegrityStore(AccountVault vault) : IIntegrityStore
{
    public async Task<IntegrityHistory> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await vault.ReadAsync(VaultDocuments.Integrity, cancellationToken).ConfigureAwait(false);
            return content is null ? IntegrityHistory.Empty : VaultDocument<IntegrityHistory>.Parse(content);
        }
        catch (Exception exception) when (exception
            is VaultDamagedException or JsonException or NewerFormatException or IOException or UnauthorizedAccessException)
        {
            return IntegrityHistory.Empty;
        }
    }

    public Task SaveAsync(IntegrityHistory history, CancellationToken cancellationToken = default) => vault.CommitAsync(
        new Dictionary<string, byte[]> { [VaultDocuments.Integrity] = VaultDocument<IntegrityHistory>.Serialize(history) },
        cancellationToken: cancellationToken);
}

/// <summary>
/// Geçmiş, hedef, Smart Mix ve arama dizini belgeleri. Her biri kasanın ayrı dosyasıdır; ay dosyaları
/// <c>History/2026/12</c> klasöründedir.
/// </summary>
internal sealed class EncryptedDocumentStore(AccountVault vault) : IDocumentStore
{
    public async Task<T?> ReadAsync<T>(string name, CancellationToken cancellationToken = default)
        where T : class
    {
        try
        {
            return await vault.ReadAsync(name, cancellationToken).ConfigureAwait(false) is { } content ? VaultDocument<T>.Parse(content) : null;
        }
        catch (Exception exception) when (exception is VaultDamagedException or JsonException or NewerFormatException)
        {
            throw new InvalidDataException($"Belge okunamadı: {name}", exception);
        }
    }

    public Task SaveAsync<T>(string name, T value, CancellationToken cancellationToken = default)
        where T : class =>
        vault.CommitAsync(new Dictionary<string, byte[]> { [name] = VaultDocument<T>.Serialize(value) }, cancellationToken: cancellationToken);

    public Task PreserveAsync(string name) => vault.PreserveDamagedAsync();

    public IReadOnlyList<string> List(string prefix) => vault.NamesStartingWith(prefix);
}
