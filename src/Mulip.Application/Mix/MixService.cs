using Mulip.Application.Diagnostics;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Playback;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Listening;

namespace Mulip.Application.Mix;

/// <summary>Kullanıcının iki tür arasında seçtiği yakınlık (0–1).</summary>
public sealed record GenreLink(Guid Id, Guid GenreA, Guid GenreB, double Strength, DateTimeOffset LastModifiedAt);

public sealed record ExcludedGenre(Guid GenreId, DateTimeOffset LastModifiedAt);

/// <param name="Signature">Gizlendiği andaki koşullar; değişince öneri yeniden görünebilir.</param>
public sealed record HiddenSuggestion(Guid SongId, string Signature, DateTimeOffset HiddenAt);

/// <summary>Kaldırılan bağ, dışlama veya gizlemenin izi; eski bir yedek birleştirilirse geri gelmesin.</summary>
/// <param name="Key"><see cref="MixSettings.KeyOf(GenreLink)"/> ve benzerlerinin verdiği anahtar.</param>
public sealed record RemovedMixItem(string Key, DateTimeOffset RemovedAt);

public sealed record MixSettings
{
    public const int DefaultDiscovery = 20;
    public const int MaxDiscovery = 50;

    public static MixSettings Default { get; } = new();

    public IReadOnlyList<GenreLink> Links { get; init; } = [];

    public IReadOnlyList<ExcludedGenre> Excluded { get; init; } = [];

    public IReadOnlyList<HiddenSuggestion> Hidden { get; init; } = [];

    /// <summary>Az dinlenen yakın şarkıların payı (%).</summary>
    public int DiscoveryPercent { get; init => field = Math.Clamp(value, 0, MaxDiscovery); } = DefaultDiscovery;

    /// <summary>Keşif payının değiştiği an; hiç değişmediyse boştur.</summary>
    public DateTimeOffset? DiscoveryChangedAt { get; init; }

    public IReadOnlyList<RemovedMixItem> Removed { get; init; } = [];

    public static string KeyOf(GenreLink link) => $"link:{string.Join('|', new[] { link.GenreA, link.GenreB }.Order())}";

    public static string KeyOf(ExcludedGenre item) => $"excluded:{item.GenreId}";

    public static string KeyOf(HiddenSuggestion item) => $"hidden:{item.SongId}";

    public IEnumerable<string> Keys() => Links.Select(KeyOf).Concat(Excluded.Select(KeyOf)).Concat(Hidden.Select(KeyOf));

    public bool IsValid() => Links is not null && Excluded is not null && Hidden is not null && Removed is not null
        && Links.All(link => link is { Strength: >= 0 and <= 1 } && link.GenreA != link.GenreB)
        && Links.DistinctBy(link => GenreMap.Key(link.GenreA, link.GenreB)).Count() == Links.Count;
}

/// <summary>Smart Mix ayarı ve önerileri. Profil, geçmiş veya kütüphane değişince yeniden hesaplanır.</summary>
public sealed class MixService(IDocumentStore store, ListeningHistory history, LibraryService library, TimeProvider clock, Random random) : IQueueMixer
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private MixProfile? _profile;
    private (IReadOnlyList<ListeningEvent>? Events, LibraryData? Library, MixSettings? Settings, DateTimeOffset At) _source;
    private bool _canSave;

    public MixSettings Settings { get; private set; } = MixSettings.Default;

    public event EventHandler? Changed;

    /// <summary>Son dizilen kuyruktaki şarkıların nedenleri.</summary>
    public IReadOnlyDictionary<Guid, MixReason> Reasons { get; private set; } = new Dictionary<Guid, MixReason>();

    public MixReason ReasonOf(Guid songId) => Reasons.GetValueOrDefault(songId) ?? Profile.Explain(songId);

    public MixProfile Profile
    {
        get
        {
            var now = clock.GetUtcNow();
            if (_profile is null || !ReferenceEquals(_source.Events, history.Events) || !ReferenceEquals(_source.Library, library.Current)
                || !ReferenceEquals(_source.Settings, Settings) || now - _source.At > TimeSpan.FromHours(1))
            {
                _source = (history.Events, library.Current, Settings, now);
                _profile = new MixProfile(library.Current, history.Events, Settings, now);
            }

            return _profile;
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = await store.ReadAsync<MixSettings>(DocumentNames.Mix, cancellationToken) ?? MixSettings.Default;
            (Settings, _canSave) = settings.IsValid() ? (settings, true) : throw new InvalidDataException(DocumentNames.Mix);
        }
        catch (InvalidDataException)
        {
            await store.PreserveAsync(DocumentNames.Mix);
            (Settings, _canSave) = (MixSettings.Default, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("smart-mix", exception);
            (Settings, _canSave) = (MixSettings.Default, false);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool IsExcluded(Guid songId) => Profile.IsExcluded(songId);

    public IReadOnlyList<Guid> Order(IReadOnlyList<Guid> songs, Guid? previous)
    {
        var choices = Profile.Order(songs, previous, random);
        Reasons = choices.ToDictionary(choice => choice.SongId, choice => choice.Reason);
        return [.. choices.Select(choice => choice.SongId)];
    }

    /// <returns>Kaydedilemediyse <c>false</c>; ayar eski hâlinde kalır.</returns>
    public Task<bool> SetLinkAsync(Guid first, Guid second, double strength) => first == second ? Task.FromResult(false) : ChangeAsync(settings => settings with
    {
        Links =
        [
            .. settings.Links.Where(link => GenreMap.Key(link.GenreA, link.GenreB) != GenreMap.Key(first, second)),
            new GenreLink(Guid.NewGuid(), first, second, Math.Clamp(Math.Round(strength, 2), 0, 1), clock.GetUtcNow()),
        ],
    });

    /// <summary>Kullanıcının bağını kaldırır; yerleşik harita ve alışkanlık yeniden geçerli olur.</summary>
    public Task<bool> ResetLinkAsync(Guid first, Guid second) => ChangeAsync(settings => settings with
    {
        Links = [.. settings.Links.Where(link => GenreMap.Key(link.GenreA, link.GenreB) != GenreMap.Key(first, second))],
    });

    public Task<bool> SetExcludedAsync(Guid genreId, bool isExcluded) => ChangeAsync(settings => settings with
    {
        Excluded =
        [
            .. settings.Excluded.Where(item => item.GenreId != genreId),
            .. isExcluded ? [new ExcludedGenre(genreId, clock.GetUtcNow())] : Array.Empty<ExcludedGenre>(),
        ],
    });

    public Task<bool> SetDiscoveryAsync(int percent) => ChangeAsync(settings => settings with { DiscoveryPercent = percent });

    /// <summary>Bağları, dışlamaları ve keşif payını varsayılana döndürür; gizlenen öneriler kalır.</summary>
    public Task<bool> ResetAsync() => ChangeAsync(settings => MixSettings.Default with { Hidden = settings.Hidden });

    /// <summary>Gizlenen öneriler dahil her şeyi varsayılana döndürür.</summary>
    public Task<bool> ClearAsync() => ChangeAsync(_ => MixSettings.Default);

    public Task<bool> HideAsync(Guid songId) => ChangeAsync(settings => settings with
    {
        Hidden = [.. settings.Hidden.Where(item => item.SongId != songId), new HiddenSuggestion(songId, Profile.SignatureOf(songId), clock.GetUtcNow())],
    });

    public Task<bool> UnhideAsync(Guid songId) => ChangeAsync(settings => settings with { Hidden = [.. settings.Hidden.Where(item => item.SongId != songId)] });

    /// <summary>Varsayılana dönmeyi geri alır; o zamandan beri kurulan bağlar, dışlamalar, keşif payı ve gizlenen öneriler korunur.</summary>
    /// <param name="before">Varsayılana dönmeden önceki ayar.</param>
    public Task<bool> UndoResetAsync(MixSettings before) => ChangeAsync(settings => settings with
    {
        Links = [.. settings.Links.UnionBy(before.Links, link => GenreMap.Key(link.GenreA, link.GenreB))],
        Excluded = [.. settings.Excluded.UnionBy(before.Excluded, item => item.GenreId)],
        DiscoveryPercent = settings.DiscoveryPercent == MixSettings.DefaultDiscovery ? before.DiscoveryPercent : settings.DiscoveryPercent,
    });

    /// <summary>Kaldırılanlara iz bırakır, yeniden eklenenin izini siler.</summary>
    private static MixSettings WithMarks(MixSettings before, MixSettings after, DateTimeOffset now)
    {
        var keys = after.Keys().ToHashSet();
        return after with
        {
            Removed =
            [
                .. before.Removed.Where(item => !keys.Contains(item.Key)),
                .. before.Keys().Where(key => !keys.Contains(key)).Select(key => new RemovedMixItem(key, now)),
            ],
            DiscoveryChangedAt = after.DiscoveryPercent == before.DiscoveryPercent ? before.DiscoveryChangedAt : now,
        };
    }

    private async Task<bool> ChangeAsync(Func<MixSettings, MixSettings> change)
    {
        await _lock.WaitAsync();
        try
        {
            var before = Settings;
            Settings = WithMarks(before, change(before), clock.GetUtcNow());
            try
            {
                if (!_canSave)
                {
                    throw new IOException("Ayar okunamamıştı; üzerine yazılmaz.");
                }

                await store.SaveAsync(DocumentNames.Mix, Settings);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Errors.Report("smart-mix", exception);
                Settings = before;
                return false;
            }
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
