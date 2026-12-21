using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Core.Playback;

namespace Mulip.Application.Playback;

public enum PlaybackStatus
{
    Stopped,
    Loading,
    Playing,
    Paused,
}

public enum PlaybackProblem
{
    /// <summary>Şarkının müzik dosyası hiç yok (yalnız bilgi kaydı).</summary>
    NoFile,

    /// <summary>Dosya açılamadı veya bozuk; varsa sıradaki şarkıya geçildi.</summary>
    FileFailed,

    DeviceLost,
}

/// <summary>
/// Oynatmanın tek merkezî durumu. Sayfa değişimi çalmayı etkilemez. Motorun olayları <see cref="Tick"/> içinde
/// işlenir; bütün üyeler aynı iş parçacığından (arayüz) çağrılır.
/// </summary>
public sealed class PlaybackService : IAsyncDisposable
{
    private static readonly TimeSpan PrepareAhead = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan SleepGap = TimeSpan.FromSeconds(15);

    /// <summary>Şarkının başındaysa "önceki" bir önceki şarkıya, değilse şarkının başına gider.</summary>
    private static readonly TimeSpan RestartThreshold = TimeSpan.FromSeconds(3);

    private readonly IMediaStore? _media;
    private readonly IPlaybackStateStore _store;
    private readonly LibraryService _library;
    private readonly IPlaybackEngine _engine;
    private readonly PreferencesService _preferences;
    private readonly TimeProvider _clock;
    private readonly Random _random;
    private readonly ListeningHistory? _history;
    private readonly IQueueMixer? _mixer;
    private HashSet<Guid> _playable = [];
    private LibraryData? _playableSource;
    private Guid? _token;
    private (Guid Token, Guid ItemId)? _prepared;
    private AudioSettings _appliedSettings;
    private TimeSpan _restoredPosition;
    private DateTimeOffset _lastSave;
    private DateTimeOffset _lastTick;
    private PlaybackState? _savedState;
    private int _failuresInRow;
    private ListeningAttempt? _attempt;

    /// <summary>Motor aynı şarkı için yeniden başlatıldıysa önceki bölümün süresi.</summary>
    private TimeSpan _attemptBase;
    private bool _isLoaded;
    private bool _isDisposed;

    public PlaybackService(
        IWorkspace workspace, LibraryService library, IPlaybackEngine engine, PreferencesService preferences,
        TimeProvider clock, Random random, ListeningHistory? history = null, IQueueMixer? mixer = null)
    {
        _history = history;
        _mixer = mixer;
        _media = workspace.Media;
        _store = workspace.PlaybackState;
        _library = library;
        _engine = engine;
        _preferences = preferences;
        _clock = clock;
        _random = random;
        _lastSave = _lastTick = clock.GetUtcNow();
        _appliedSettings = preferences.Current.Audio;
        _engine.Apply(_appliedSettings);
        _library.Changed += OnLibraryChanged;
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>Durum, şarkı veya kuyruk değişti.</summary>
    public event EventHandler? Changed;

    /// <summary>Kullanıcıya bildirilecek bir sorun oluştu.</summary>
    public event EventHandler<PlaybackProblem>? ProblemOccurred;

    public PlaybackStatus Status { get; private set; }

    public PlaybackQueue Queue { get; private set; } = PlaybackQueue.Empty;

    public SongSummary? CurrentSong => Queue.Current() is { } item ? LibraryQueries.FindSong(_library.Current, item.SongId) : null;

    public int Volume { get; private set; } = PlaybackState.Default.Volume;

    public bool IsMuted { get; private set; }

    public SleepTimer? SleepTimer { get; private set; }

    public bool IsActive => Status is PlaybackStatus.Playing or PlaybackStatus.Loading;

    public bool HasNext => Queue.Next(isAutomatic: false) is not null;

    public TimeSpan Position => _token is null ? _restoredPosition : _engine.Snapshot.Position;

    public TimeSpan Duration => _token is not null && _engine.Snapshot.Duration is var duration && duration > TimeSpan.Zero
        ? duration
        : TimeSpan.FromSeconds(CurrentSong?.Song.Duration.TotalSeconds ?? 0);

    /// <summary>Çalan şarkıdan gerçekten dinlenen süre; duraklatma ve atlanan bölümler sayılmaz.</summary>
    public TimeSpan Listened => _token is null ? TimeSpan.Zero : _engine.Snapshot.Listened;

    /// <summary>Şarkının çalınabilir bir müzik dosyası var mı? Dosyası olmayan kayıtlar sıraya alınmaz ve soluk görünür.</summary>
    public bool HasFile(Guid songId) => Playable().Contains(songId);

    /// <summary>Son oturumun kuyruğunu ve konumunu geri yükler; çalmaya başlamaz. Kütüphane önceden yüklenmiş olmalıdır.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var state = await _store.LoadAsync(cancellationToken);
        Queue = state.Queue.RemoveWhere(item => !HasFile(item.SongId));
        Volume = Math.Clamp(state.Volume, 0, 100);
        IsMuted = state.IsMuted;
        _engine.SetVolume(Volume, IsMuted);

        // Çalan şarkı bu arada silindiyse yerine gelenin ortasından başlanmaz.
        _restoredPosition = Queue.CurrentId == state.Queue.CurrentId && state.PositionSeconds is >= 0 and < 1_000_000
            ? TimeSpan.FromSeconds(state.PositionSeconds)
            : TimeSpan.Zero;
        Status = Queue.Current() is null ? PlaybackStatus.Stopped : PlaybackStatus.Paused;
        _savedState = state;
        _isLoaded = true;
        if (state.Listening is { } interrupted && interrupted.Listened >= ListeningRules.MinRecorded && _history is not null)
        {
            // Uygulama çökmüş: son saklanan süre geçmişe yazılır.
            await _history.AddAsync(interrupted.ToEvent(ListeningEnd.Interrupted, interrupted.SeenAt));
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Kuyruğu verilen listeyle değiştirir ve seçilen şarkıdan başlar. Dosyası olmayanlar atlanır.</summary>
    /// <param name="source">Listenin geldiği yer; "nereden çalınıyor" bilgisi olarak saklanır.</param>
    public void PlayFrom(IReadOnlyList<Guid> songIds, Guid startSongId, QueueSource? source = null)
    {
        if (!HasFile(startSongId))
        {
            ProblemOccurred?.Invoke(this, PlaybackProblem.NoFile);
            return;
        }

        var songs = songIds.Where(HasFile).ToList();
        var start = songs.IndexOf(startSongId);
        if (start < 0)
        {
            (songs, start) = ([startSongId], 0);
        }

        var mode = Queue.Mode;
        Queue = Queue.Start(songs, start, _random) with { Source = source };
        if (mode == ShuffleMode.Smart && _mixer is not null)
        {
            Queue = Queue.SetSmart(_mixer.Order);
        }

        _failuresInRow = 0;
        PlayCurrent(TimeSpan.Zero);
        _ = SaveAsync();
    }

    /// <summary>Sıradaki belirli öğeyi baştan çalar (ör. sıra listesinde çift tıklama).</summary>
    public void PlayItem(Guid itemId)
    {
        Queue = Queue.MoveTo(itemId);
        _failuresInRow = 0;
        PlayCurrent(TimeSpan.Zero);
    }

    /// <summary>Çalıyorsa duraklatır, duraklamışsa sürdürür (Boşluk tuşu).</summary>
    public void TogglePlay()
    {
        if (IsActive)
        {
            Pause();
        }
        else
        {
            Resume();
        }
    }

    /// <summary>Duraklatır ve konumu kaydeder; uygulama kapanıp açılınca aynı yerden sürer.</summary>
    public void Pause()
    {
        if (IsActive)
        {
            _engine.Pause();
            SetStatus(PlaybackStatus.Paused);
            _ = SaveAsync();
        }
    }

    /// <summary>Kaldığı yerden sürdürür. Uygulama yeni açıldıysa son oturumdaki konumdan çalmaya başlar.</summary>
    public void Resume()
    {
        if (IsActive || Queue.Current() is null)
        {
            return;
        }

        if (_token is null)
        {
            PlayCurrent(_restoredPosition);
        }
        else
        {
            _engine.SetFade(1);
            _engine.Resume();
            SetStatus(PlaybackStatus.Playing);
        }
    }

    /// <summary>Sıradaki şarkıya geçer. Tekrar kapalıysa ve sıra bittiyse bir şey yapmaz.</summary>
    public void Next()
    {
        if (Queue.Next(isAutomatic: false) is { } next)
        {
            PlayItem(next.Id);
        }
    }

    /// <summary>Şarkı 3 saniyeden uzun çaldıysa başa sarar; değilse önceki şarkıya geçer (müzik çalarlardaki alışılmış davranış).</summary>
    public void Previous()
    {
        if (Position > RestartThreshold || Queue.Previous() is not { } previous)
        {
            Seek(TimeSpan.Zero);
        }
        else
        {
            PlayItem(previous.Id);
        }
    }

    /// <summary>Şarkıda verilen konuma atlar; konum 0 ile şarkı süresi arasına sınırlanır.</summary>
    public void Seek(TimeSpan position)
    {
        Observe();
        var target = TimeSpan.FromSeconds(Math.Clamp(position.TotalSeconds, 0, Math.Max(0, Duration.TotalSeconds)));
        if (_token is null)
        {
            _restoredPosition = target;
        }
        else
        {
            _engine.Seek(target);
            _attempt = _attempt is null ? null : _attempt with { Position = target };
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ses düzeyini 0–100 arasında ayarlar ve sessizi kapatır.</summary>
    public void SetVolume(int volume)
    {
        Volume = Math.Clamp(volume, 0, 100);
        IsMuted = false;
        _engine.SetVolume(Volume, IsMuted);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Sesi kapatır veya açar; ses düzeyi değişmez.</summary>
    public void ToggleMute()
    {
        IsMuted = !IsMuted;
        _engine.SetVolume(Volume, IsMuted);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Kapalı → rastgele → Smart Mix → kapalı.</summary>
    public void CycleShuffle() => SetShuffle(Queue.Mode switch
    {
        ShuffleMode.Off => ShuffleMode.Random,
        ShuffleMode.Random when _mixer is not null => ShuffleMode.Smart,
        _ => ShuffleMode.Off,
    });

    /// <summary>Karıştırmayı ayarlar: kapalı (özgün sıra), rastgele veya Smart Mix. Çalan şarkı yerinde kalır.</summary>
    public void SetShuffle(ShuffleMode mode) => ChangeQueue(mode == ShuffleMode.Smart && _mixer is not null
        ? Queue.SetSmart(_mixer.Order)
        : Queue.SetShuffle(mode != ShuffleMode.Off, _random));

    /// <summary>Smart Mix sırasını yeniler. Çalan şarkı, öncesi ve elle eklenenler yerinde kalır.</summary>
    public void RebuildMix()
    {
        if (Queue.Mode == ShuffleMode.Smart)
        {
            SetShuffle(ShuffleMode.Smart);
        }
    }

    /// <summary>Rastgele karıştırılmış kuyruğu yeniden karıştırır (çalan şarkı, öncesi ve elle eklenenler yerinde kalır).</summary>
    public void Reshuffle()
    {
        if (Queue.Mode == ShuffleMode.Random)
        {
            ChangeQueue(Queue.Reshuffle(_random));
        }
    }

    /// <summary>Verilen şarkılardan yeni bir Smart Mix başlatır.</summary>
    /// <returns>Çalınabilecek şarkı yoksa <c>false</c>.</returns>
    public bool StartMix(IReadOnlyList<Guid> songIds, int limit)
    {
        var order = _mixer?.Order([.. songIds.Where(HasFile)], null).Take(limit).ToList() ?? [];
        if (order.Count == 0)
        {
            return false;
        }

        Queue = Queue.Start(order, 0, _random) with { IsShuffled = true, IsSmart = true, Source = new(QueueSourceKind.Mix) };
        _failuresInRow = 0;
        PlayCurrent(TimeSpan.Zero);
        _ = SaveAsync();
        return true;
    }

    /// <summary>Tekrar düğmesi: kapalı → hepsini tekrarla → bu şarkıyı tekrarla → kapalı.</summary>
    public void CycleRepeat() => ChangeQueue(Queue with
    {
        Repeat = Queue.Repeat switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off,
        },
    });

    /// <summary>Çalan şarkıdan sonra çalınacak. Kuyruk boşsa şarkı hazır bekler, kendiliğinden başlamaz.</summary>
    /// <returns>Şarkının dosyası yoksa <c>false</c>.</returns>
    public bool PlayNext(Guid songId) => AddToQueue(songId, Queue.PlayNext);

    /// <returns>Şarkının dosyası yoksa <c>false</c>.</returns>
    public bool Enqueue(Guid songId) => AddToQueue(songId, Queue.Append);

    /// <summary>Sıradaki öğeyi yeni yerine taşır (sürükle-bırak veya Alt + ok).</summary>
    public void MoveInQueue(Guid itemId, int targetIndex) => ChangeQueue(Queue.Move(itemId, targetIndex));

    /// <summary>Öğeyi sıradan çıkarır; çalan şarkı çıkarılırsa sonraki şarkı onun yerini alır.</summary>
    public void RemoveFromQueue(Guid itemId) => RemoveItems(item => item.Id == itemId);

    /// <summary>Çalan şarkı dışında sıradaki her şeyi temizler; müzik kesilmez.</summary>
    public void ClearQueue() => ChangeQueue(Queue.Clear());

    /// <summary>Uyku zamanlayıcısını kurar veya kaldırır (boş verilirse). Süre dolarken ses yavaşça kısılır.</summary>
    public void SetSleepTimer(SleepTimer? timer)
    {
        SleepTimer = timer;
        _engine.SetFade(1);
        PrepareNext();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Saniyede birkaç kez çağrılır: motor olaylarını işler, sıradakini hazırlar, zamanlayıcıyı yürütür.</summary>
    public void Tick()
    {
        Observe();
        while (!_isDisposed && _engine.TryTakeEvent(out var engineEvent))
        {
            Handle(engineEvent);
        }

        if (_isDisposed)
        {
            return;
        }

        // Uyku bildirimi her bilgisayarda gelmez. Çağrılar arasında uzun boşluk, bilgisayarın uyuduğunu gösterir.
        var now = _clock.GetUtcNow();
        var gap = now - _lastTick;
        _lastTick = now;
        if (gap > SleepGap)
        {
            Pause();
        }

        if (Status == PlaybackStatus.Loading && !_engine.Snapshot.IsLoading)
        {
            SetStatus(PlaybackStatus.Playing);
        }

        PrepareNext();
        RunSleepTimer();
        if (IsActive && _clock.GetUtcNow() - _lastSave >= SaveInterval)
        {
            _ = SaveAsync();
        }
    }

    /// <summary>Durdurur ve durumu saklar: hesap kilitlenirken, alan değişirken ve uygulama kapanırken.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _library.Changed -= OnLibraryChanged;
        _preferences.Changed -= OnPreferencesChanged;

        // Konum, motor durmadan önce okunur. Süren dinleme geçmişe yazılır ve kuyruk durumundan çıkar.
        Observe();
        var position = Position;
        var recording = EndAttempt(ListeningEnd.Stopped);
        var saving = SaveAsync(position);
        _engine.Stop();
        await saving.ConfigureAwait(false);
        await recording.ConfigureAwait(false);
    }

    private void Handle(EngineEvent engineEvent)
    {
        switch (engineEvent.Kind)
        {
            case EngineEventKind.TrackStarted when _prepared is { } prepared && prepared.Token == engineEvent.Token:
                FinishAttempt(engineEvent.PreviousEnd);
                _token = prepared.Token;
                _prepared = null;
                _failuresInRow = 0;
                MoveForward(prepared.ItemId);
                BeginAttempt(TimeSpan.Zero);
                Changed?.Invoke(this, EventArgs.Empty);
                break;

            case EngineEventKind.Ended when engineEvent.Token == _token:
                FinishAttempt();
                HandleEnd();
                break;

            case EngineEventKind.Failed when engineEvent.Token == _token:
                HandleFailure();
                break;

            case EngineEventKind.DeviceLost:
                SetStatus(Queue.Current() is null ? PlaybackStatus.Stopped : PlaybackStatus.Paused);
                ProblemOccurred?.Invoke(this, PlaybackProblem.DeviceLost);
                break;
        }
    }

    private void HandleEnd()
    {
        _failuresInRow = 0;
        var next = Queue.Next(isAutomatic: true);
        if (SleepTimer is { EndsAt: null })
        {
            SleepTimer = null;
            StopAt(next ?? Queue.Current());
        }
        else if (next is not null)
        {
            MoveForward(next.Id);
            PlayCurrent(TimeSpan.Zero);
        }
        else
        {
            // Kuyruk bitti: baştan çalınmaya hazır bekler.
            StopAt(Queue.Items.Count > 0 ? Queue.Items[0] : null);
        }
    }

    /// <summary>Smart Mix'te bütün şarkılar bir kez çalınca yeni tur yeni sırayla başlar.</summary>
    private void MoveForward(Guid itemId)
    {
        var isNewRound = Queue.Mode == ShuffleMode.Smart && Queue.Items.Count > 1 && Queue.Items[0].Id == itemId && Queue.CurrentId == Queue.Items[^1].Id;
        Queue = Queue.MoveTo(itemId);
        if (isNewRound)
        {
            Queue = Queue.SetSmart(_mixer!.Order);
        }
    }

    /// <summary>Bozuk dosya müziği durdurmaz; ama bütün kuyruk bozuksa sonsuza kadar denenmez.</summary>
    private void HandleFailure()
    {
        _ = EndAttempt(ListeningEnd.Stopped);
        _token = null;
        _failuresInRow++;
        ProblemOccurred?.Invoke(this, PlaybackProblem.FileFailed);
        if (IsActive && _failuresInRow < Queue.Items.Count && Queue.Next(isAutomatic: false) is { } next)
        {
            Queue = Queue.MoveTo(next.Id);
            PlayCurrent(TimeSpan.Zero);
        }
        else
        {
            StopAt(Queue.Current());
        }
    }

    private void PlayCurrent(TimeSpan start)
    {
        Observe();
        _ = EndAttempt(ListeningEnd.Skipped);
        if (Queue.Current() is not { } item || CreateTrack(item) is not { } track)
        {
            StopAt(Queue.Current());
            return;
        }

        _token = track.Token;
        _prepared = null;
        _restoredPosition = TimeSpan.Zero;
        _engine.SetFade(1);
        _engine.Play(track, start, startPaused: false);
        BeginAttempt(start);
        SetStatus(PlaybackStatus.Loading);
    }

    /// <summary>Çalmayı bitirir; verilen şarkı baştan başlamaya hazır bekler.</summary>
    private void StopAt(QueueItem? item)
    {
        Observe();
        _ = EndAttempt(ListeningEnd.Stopped);
        _engine.Stop();
        _token = null;
        _prepared = null;
        _restoredPosition = TimeSpan.Zero;
        Queue = Queue with { CurrentId = item?.Id };
        SetStatus(item is null ? PlaybackStatus.Stopped : PlaybackStatus.Paused);
        _ = SaveAsync();
    }

    /// <summary>Şarkının sonuna yaklaşınca sıradakini hazırlar; kuyruk veya tekrar değişirse hazırlığı yeniler.</summary>
    private void PrepareNext()
    {
        var ahead = PrepareAhead + TimeSpan.FromSeconds(_appliedSettings.CrossfadeSeconds);
        var isNear = IsActive && _token is not null && Duration > TimeSpan.Zero && Duration - Position <= ahead;
        var next = isNear && SleepTimer is not { EndsAt: null } ? Queue.Next(isAutomatic: true) : null;
        if (next?.Id == _prepared?.ItemId)
        {
            return;
        }

        var track = next is null ? null : CreateTrack(next);
        _prepared = track is null ? null : (track.Token, next!.Id);
        _engine.Prepare(track);
    }

    private EngineTrack? CreateTrack(QueueItem item)
    {
        var library = _library.Current;
        if (_media is not { } media || library.Media.FirstOrDefault(asset => asset.SongId == item.SongId) is not { } asset)
        {
            return null;
        }

        return new EngineTrack(Guid.NewGuid(), () => media.OpenAudio(asset.Id), GainOf(library, asset));
    }

    /// <summary>ReplayGain çarpanı. Artış, parçanın en yüksek örneğini sınırın üstüne çıkaramaz.</summary>
    private double GainOf(LibraryData library, MediaAsset asset)
    {
        double? gain = asset.TrackGain, peak = asset.TrackPeak;
        if (_appliedSettings.Normalization == NormalizationMode.Album
            && library.AlbumTracks.FirstOrDefault(entry => entry.SongId == asset.SongId) is { } entry
            && library.Albums.FirstOrDefault(other => other.Id == entry.AlbumId) is { AlbumGain: not null } album)
        {
            (gain, peak) = (album.AlbumGain, album.AlbumPeak);
        }

        if (_appliedSettings.Normalization == NormalizationMode.Off || gain is null)
        {
            return 1;
        }

        var factor = Math.Pow(10, gain.Value / 20);
        return peak > 0 ? Math.Min(factor, 1 / peak.Value) : Math.Min(factor, 1);
    }

    private void RunSleepTimer()
    {
        if (SleepTimer is not { } timer)
        {
            return;
        }

        var remaining = timer.EndsAt is { } endsAt ? endsAt - _clock.GetUtcNow() : Duration - Position;
        if (timer.EndsAt is not null && remaining <= TimeSpan.Zero)
        {
            // Kısma, yeniden çalmaya başlanınca kaldırılır; duraklatma anında ses yükselmez.
            SleepTimer = null;
            Pause();
            Changed?.Invoke(this, EventArgs.Empty);
        }
        else if (IsActive && Duration > TimeSpan.Zero)
        {
            _engine.SetFade(Math.Clamp(remaining / SleepTimer.FadeLength, 0, 1));
        }
    }

    private bool AddToQueue(Guid songId, Func<Guid, PlaybackQueue> add)
    {
        if (!HasFile(songId))
        {
            ProblemOccurred?.Invoke(this, PlaybackProblem.NoFile);
            return false;
        }

        var isFirst = Queue.Current() is null;
        var queue = add(songId);
        if (isFirst)
        {
            queue = queue with { CurrentId = queue.Items[0].Id, Source = null };
            Status = PlaybackStatus.Paused;
        }

        ChangeQueue(queue);
        return true;
    }

    private void ChangeQueue(PlaybackQueue queue)
    {
        Queue = queue;
        PrepareNext();
        Changed?.Invoke(this, EventArgs.Empty);
        _ = SaveAsync();
    }

    private void RemoveItems(Func<QueueItem, bool> shouldRemove)
    {
        var before = Queue.CurrentId;
        var queue = Queue.RemoveWhere(shouldRemove);
        if (ReferenceEquals(queue, Queue))
        {
            return;
        }

        if (queue.CurrentId == before)
        {
            ChangeQueue(queue);
            return;
        }

        Queue = queue;
        if (IsActive && queue.Current() is not null)
        {
            PlayCurrent(TimeSpan.Zero);
        }
        else
        {
            StopAt(queue.Current());
        }
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        // Yüklenirken veya hata durumunda kütüphane geçici olarak boştur; kuyruk bu yüzden silinmez.
        if (_isLoaded && _library.State == LibraryState.Ready)
        {
            RemoveItems(item => !HasFile(item.SongId));
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        var settings = _preferences.Current.Audio;
        if (settings == _appliedSettings)
        {
            return;
        }

        var changesGain = settings.Normalization != _appliedSettings.Normalization;
        _appliedSettings = settings;
        _engine.Apply(settings);
        if (changesGain && _token is not null && Queue.Current() is { } item && CreateTrack(item) is { } track)
        {
            // Yeni düzey hemen duyulsun diye aynı yerden devam edilir; dinleme bölünmez.
            Observe();
            _attemptBase = _attempt?.Listened ?? TimeSpan.Zero;
            var position = Position;
            _token = track.Token;
            _prepared = null;
            _engine.Play(track, position, startPaused: !IsActive);
        }
    }

    private void BeginAttempt(TimeSpan start)
    {
        _attemptBase = TimeSpan.Zero;
        var now = _clock.GetUtcNow();
        _attempt = _history is not null && Queue.Current() is { } item && ListeningHistory.Describe(_library.Current, item.SongId, TimeSpan.Zero) is { } song
            ? new ListeningAttempt
            {
                Id = Guid.NewGuid(), SongId = item.SongId, StartedAt = now, SeenAt = now, StartPosition = start, Position = start, Song = song,
            }
            : null;
    }

    /// <summary>Duyulan süreyi motordan okur. Parça değişmişse okunmaz; yeni parçanın süresi eskisine yazılmasın.</summary>
    private void Observe()
    {
        if (_attempt is { } attempt && _engine.Snapshot is var snapshot && snapshot.Token is { } token && token == _token && !snapshot.IsLoading)
        {
            _attempt = attempt with
            {
                Listened = _attemptBase + snapshot.Listened,
                Position = snapshot.Position,
                SeenAt = _clock.GetUtcNow(),
                Song = snapshot.Duration > TimeSpan.Zero ? attempt.Song with { Duration = snapshot.Duration } : attempt.Song,
            };
        }
    }

    /// <summary>
    /// Şarkı kendi sonuna ulaştı. Son okumadan sonra çalan kısım da duyulmuştur; yumuşak geçişte sıradakinin üstüne
    /// binen son saniyeler sayılmaz.
    /// </summary>
    private void FinishAttempt(TimeSpan? left = null)
    {
        if (_attempt is { } attempt)
        {
            var end = left ?? attempt.Song.Duration - TimeSpan.FromSeconds(_appliedSettings.CrossfadeSeconds);
            var rest = end - attempt.Position;
            _attempt = rest > TimeSpan.Zero ? attempt with { Listened = attempt.Listened + rest, Position = end } : attempt;
        }

        _ = EndAttempt(ListeningEnd.Finished);
    }

    private Task EndAttempt(ListeningEnd end)
    {
        var attempt = _attempt;
        _attempt = null;
        return attempt is not null && attempt.Listened >= ListeningRules.MinRecorded
            ? _history!.AddAsync(attempt.ToEvent(end, _clock.GetUtcNow()))
            : Task.CompletedTask;
    }

    private HashSet<Guid> Playable()
    {
        if (!ReferenceEquals(_playableSource, _library.Current))
        {
            _playableSource = _library.Current;
            _playable = _media is null ? [] : [.. _playableSource.Media.Select(media => media.SongId)];
        }

        return _playable;
    }

    private void SetStatus(PlaybackStatus status)
    {
        Status = status;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task SaveAsync(TimeSpan? position = null)
    {
        // Yüklenmemiş durum, kayıtlı kuyruğun üzerine yazılmaz.
        if (!_isLoaded)
        {
            return;
        }

        _lastSave = _clock.GetUtcNow();
        var state = new PlaybackState
        {
            Queue = Queue,
            PositionSeconds = (position ?? Position).TotalSeconds,
            Volume = Volume,
            IsMuted = IsMuted,
            Listening = _attempt is { } attempt && attempt.Listened >= ListeningRules.MinRecorded ? attempt : null,
        };
        if (state == _savedState)
        {
            return;
        }

        _savedState = state;
        try
        {
            await _store.SaveAsync(state).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("playback-state", exception);
            _savedState = null;

            // Konum kaydedilemese de müzik sürer; sonraki kayıtta yeniden denenir.
        }
    }
}
