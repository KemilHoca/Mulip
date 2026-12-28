using Mulip.Application.Diagnostics;
using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Application.Lyrics;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;

namespace Mulip.Application.Import;

public enum ImportState
{
    /// <summary>Oturum yok; ön izleme yapılabilir.</summary>
    Idle,

    Running,

    /// <summary>Süren en çok iki iş tamamlanıyor, yenisi başlatılmıyor.</summary>
    Stopping,

    /// <summary>Durduruldu veya uygulama kapandı: devam et, geri al veya aktarılanlarla bitir.</summary>
    Paused,

    /// <summary>Bekleyen iş kalmadı; sonuç gösteriliyor.</summary>
    Finished,
}

public enum ImportStage
{
    Converting,
    Analyzing,
    Saving,
}

/// <summary>Şu anda işlenen şarkı.</summary>
public sealed record ActiveImport(Guid SongId, string Title, ImportStage Stage, double Progress);

/// <summary>
/// İçe aktarma oturumunu yürütür. Her şarkı için sıra: geçici klasörde dönüştür ve doğrula → ses ölçümü →
/// dosyayı yerine taşı → kütüphaneye kaydet → oturumu güncelle. Hangi adımda kesilirse kesilsin kütüphanede
/// dosyası olmayan şarkı oluşmaz ve kaynak dosyaya yazılmaz.
/// </summary>
public sealed class ImportService(
    IWorkspace workspace,
    LibraryService library,
    IAudioConverter converter,
    ILoudnessAnalyzer analyzer,
    IArtworkProcessor artworkProcessor,
    IMediaReader reader,
    IMediaToolchain toolchain,
    TimeProvider clock) : IDisposable, IAsyncDisposable
{
    private const int MaxParallelJobs = 2;
    private const long ReservedBytes = 200L * 1024 * 1024;

    private readonly IMediaStore _store = workspace.Media;
    private readonly IFileStore _artwork = workspace.Artwork;
    private readonly IFileStore _lyrics = workspace.Lyrics;
    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private readonly CancellationTokenSource _shutdown = new();
    private readonly Lock _stateLock = new();
    private readonly Dictionary<Guid, ActiveImport> _active = [];
    private Task _run = Task.CompletedTask;

    public bool IsToolchainAvailable => toolchain.IsAvailable;

    public ImportState State { get; private set; }

    public ImportSession? Session { get; private set; }

    public IReadOnlyCollection<ActiveImport> Active
    {
        get
        {
            lock (_stateLock)
            {
                return [.. _active.Values];
            }
        }
    }

    public event EventHandler? Changed;

    /// <summary>Uygulama kapanırken süren dönüştürmeler kesilir; oturum yarım kaldığı yerden devam edebilir.</summary>
    public void Dispose() => _shutdown.Cancel();

    /// <summary>Keser ve son kaydın bitmesini bekler; alan hemen yeniden açılırsa iki kayıt çakışmaz.</summary>
    public async ValueTask DisposeAsync()
    {
        Dispose();
        await _run;
    }

    /// <summary>Kütüphane yüklendikten sonra çağrılır; yarım kalan oturumu bulur ve artıklarını temizler.</summary>
    public async Task LoadAsync()
    {
        if (State != ImportState.Idle || library.State != LibraryState.Ready)
        {
            return;
        }

        ImportSession? session;
        try
        {
            _shutdown.Token.ThrowIfCancellationRequested();
            _store.ClearWorkFiles();
            session = await _store.Sessions.LoadAsync(_shutdown.Token);
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
        {
            // Hesap yüklenirken kapatıldı; oturum dosyası yerinde durur ve sonraki açılışta bulunur.
            return;
        }

        if (session is null)
        {
            return;
        }

        // Çökme, dosya taşındıktan hemen sonra olmuş olabilir. Doğru durum kütüphanedir.
        var imported = ImportedIds();
        Session = session with
        {
            Items = [.. session.Items.Select(item =>
                item.Status == ImportItemStatus.Pending && imported.Contains(item.SongId)
                    ? item with { Status = ImportItemStatus.Completed }
                    : item)],
        };
        DeleteLeftovers();
        SetState(Session.Count(ImportItemStatus.Pending) > 0 ? ImportState.Paused : ImportState.Finished);
    }

    /// <summary>Onaylanan dosyalarla oturumu başlatır. İşlem arka planda sürer.</summary>
    /// <returns>Başlatılamadıysa neden; başladıysa <c>null</c>.</returns>
    public async Task<ImportError?> StartAsync(IReadOnlyList<ImportCandidate> approved)
    {
        if (State != ImportState.Idle || approved.Count == 0)
        {
            return ImportError.StorageFailed;
        }

        if (!HasSpaceFor(approved.Sum(candidate => candidate.EstimatedBytes)))
        {
            return ImportError.NotEnoughSpace;
        }

        Session = new ImportSession
        {
            Id = Guid.NewGuid(),
            StartedAt = clock.GetUtcNow(),
            Items = [.. approved.Select(candidate => candidate.Item)],
        };
        if (!await TrySaveSessionAsync())
        {
            Session = null;
            return ImportError.StorageFailed;
        }

        _run = RunAsync();
        return null;
    }

    public void Stop()
    {
        if (State == ImportState.Running)
        {
            SetState(ImportState.Stopping);
        }
    }

    /// <summary>Kaldığı yerden devam eder.</summary>
    public void Resume()
    {
        if (State == ImportState.Paused)
        {
            _run = RunAsync();
        }
    }

    /// <summary>Başarısız dosyaları yeniden sıraya alır.</summary>
    public async Task RetryFailedAsync()
    {
        if (State is not (ImportState.Finished or ImportState.Paused) || Session is null)
        {
            return;
        }

        Session = Session with
        {
            Items = [.. Session.Items.Select(item => item.Status == ImportItemStatus.Failed
                ? Refresh(item) with { Status = ImportItemStatus.Pending, Error = null }
                : item)],
        };
        await TrySaveSessionAsync();
        _run = RunAsync();
    }

    /// <summary>Oturumun eklediği her şeyi kaldırır. Kaynak dosyalara dokunmaz.</summary>
    /// <returns>Kütüphane kaydedilemediyse <c>false</c>; oturum korunur.</returns>
    public async Task<bool> RollBackAsync()
    {
        if (State != ImportState.Paused || Session is null)
        {
            return false;
        }

        var result = await library.RemoveImportedAsync([.. Session.Items.Select(item => item.SongId)], Session.CreatedProfiles);
        if (!result.Succeeded)
        {
            return false;
        }

        DeleteLeftovers();
        await CloseSessionAsync();
        return true;
    }

    /// <summary>Aktarılanları korur, bekleyenlerden vazgeçer ve sonucu gösterir.</summary>
    public async Task FinishWithImportedAsync()
    {
        if (State != ImportState.Paused || Session is null)
        {
            return;
        }

        Session = Session with { Items = [.. Session.Items.Where(item => item.Status != ImportItemStatus.Pending)] };
        await TrySaveSessionAsync();
        await UpdateAlbumGainsAsync();
        await LogAsync();
        SetState(ImportState.Finished);
    }

    private Task LogAsync()
    {
        var count = Session!.Count(ImportItemStatus.Completed);
        return library.LogAsync(OperationKinds.Import, count > 0, count);
    }

    /// <summary>Sonuç ekranını kapatır; yeni içe aktarma başlatılabilir.</summary>
    public async Task CloseAsync()
    {
        if (State == ImportState.Finished)
        {
            await CloseSessionAsync();
        }
    }

    private async Task RunAsync()
    {
        SetState(ImportState.Running);
        try
        {
            // Sıra kullanıcınındır: iş parçacıkları listeden sırayla alır.
            await Task.WhenAll(Enumerable.Range(0, MaxParallelJobs).Select(_ => WorkAsync()));
            if (Session!.Count(ImportItemStatus.Pending) == 0)
            {
                await UpdateAlbumGainsAsync();
                await LogAsync();
                SetState(ImportState.Finished);
            }
            else
            {
                SetState(ImportState.Paused);
            }
        }
        catch (OperationCanceledException)
        {
            // Çalışma alanı veya uygulama kapandı; oturum diskte bekliyor.
        }
    }

    private async Task WorkAsync()
    {
        while (State == ImportState.Running && NextItem() is { } item)
        {
            Changed?.Invoke(this, EventArgs.Empty);
            ImportError? error;
            try
            {
                error = await ImportAsync(item);
            }
            finally
            {
                lock (_stateLock)
                {
                    _active.Remove(item.SongId);
                }
            }

            Update(item.SongId, current => current with
            {
                Status = error is null ? ImportItemStatus.Completed : ImportItemStatus.Failed,
                Error = error,
            });
            await TrySaveSessionAsync();
            Changed?.Invoke(this, EventArgs.Empty);

            // Dolu diskte kalan dosyalar da başarısız olurdu; kullanıcı yer açıp devam edebilsin.
            if (error == ImportError.NotEnoughSpace)
            {
                Stop();
            }
        }
    }

    /// <summary>Sıradaki dosyayı seçer ve aynı anda "sürüyor" olarak işaretler; iki iş aynı dosyayı alamaz.</summary>
    private ImportItem? NextItem()
    {
        lock (_stateLock)
        {
            var next = Session!.Items.FirstOrDefault(item =>
                item.Status == ImportItemStatus.Pending && !_active.ContainsKey(item.SongId));
            if (next is not null)
            {
                _active[next.SongId] = new ActiveImport(next.SongId, next.Fields.Title, ImportStage.Converting, 0);
            }

            return next;
        }
    }

    private async Task<ImportError?> ImportAsync(ImportItem item)
    {
        var token = _shutdown.Token;
        try
        {
            var source = new FileInfo(item.SourcePath);
            if (!source.Exists)
            {
                return ImportError.SourceMissing;
            }

            if (source.Length != item.SourceSize || source.LastWriteTimeUtc != item.SourceModifiedUtc)
            {
                return ImportError.SourceChanged;
            }

            await using var audio = _store.CreateWork(".audio");
            var progress = new Progress<double>(value => SetActive(item, ImportStage.Converting, value, onlyIfActive: true));
            var converted = await converter.ConvertAsync(item.SourcePath, audio, progress, token);

            SetActive(item, ImportStage.Analyzing, 1);
            var loudness = await analyzer.AnalyzeAsync([audio.Content], token);
            var artwork = await PrepareArtworkAsync(item, token);

            SetActive(item, ImportStage.Saving, 1);
            return await SaveAsync(item, converted, loudness, audio, artwork);
        }
        catch (MediaException exception)
        {
            return _store.AvailableBytes < ReservedBytes / 2 ? ImportError.NotEnoughSpace : exception.Error;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("import", exception);
            return _store.AvailableBytes < ReservedBytes / 2 ? ImportError.NotEnoughSpace : ImportError.StorageFailed;
        }
    }

    /// <summary>Dosyaları yerine taşır ve kaydı yazar. Kayıt yazılamazsa taşınan dosyalar geri silinir.</summary>
    private async Task<ImportError?> SaveAsync(
        ImportItem item, ConvertedAudio converted, Loudness? loudness, IMediaWork audio, byte[]? artwork)
    {
        // Aynı albümün iki şarkısı aynı anda biterse albüm iki kez oluşmasın.
        await _saveLock.WaitAsync(_shutdown.Token);
        var isSaved = false;
        try
        {
            // Şifreli hesapta bütün dosya yeniden yazılıp doğrulanır; arayüz bu sırada beklemez.
            await Task.Run(() => _store.Commit(audio, item.MediaId, ArchiveFormat.ExtensionOf(converted.Archive)));
            if (artwork is not null)
            {
                _artwork.Save(item.ArtworkId, artwork);
            }

            var lyrics = reader.ReadLyrics(item.SourcePath);
            if (lyrics is { IsEmpty: false })
            {
                LyricsService.Write(_lyrics, item.SongId, lyrics);
            }

            var now = clock.GetUtcNow();
            var index = Session!.Items.Select((other, position) => (other.SongId, position))
                .First(entry => entry.SongId == item.SongId).position;
            var albumId = FindAlbum(item.Fields);
            var imported = new ImportedSong
            {
                SongId = item.SongId,
                Fields = item.Fields,
                AdditionalMetadata = item.AdditionalMetadata,
                Duration = new SongDuration(Math.Clamp((int)Math.Round(converted.Duration.TotalSeconds), 1, SongDuration.MaxSeconds)),

                // "En yeni üstte" sıralamasında oturumun şarkıları kullanıcının verdiği sırada görünür.
                AddedAt = Session.StartedAt.AddMilliseconds(-index),
                ArtworkId = artwork is null ? null : item.ArtworkId,
                Lyrics = lyrics is { IsEmpty: false } ? lyrics : null,
                AlbumId = albumId,
                Media = new MediaAsset
                {
                    Id = item.MediaId,
                    SongId = item.SongId,
                    Source = converted.Source,
                    Archive = converted.Archive,
                    Sha256 = converted.Sha256,
                    IsBitExact = converted.IsBitExact,
                    TrackGain = loudness?.Gain,
                    TrackPeak = loudness?.Peak,
                    LastModifiedAt = now,
                },
            };
            var result = await library.ImportSongAsync(imported);
            if (result.Error == LibraryError.ChangedOutside)
            {
                // Dosya başka bir pencereden değişmiş: güncel hâli yüklenir ve şarkı onun üzerine eklenir.
                await library.LoadAsync(_shutdown.Token);
                result = await library.ImportSongAsync(imported);
            }

            isSaved = result.Succeeded;
            if (!isSaved)
            {
                return ImportError.StorageFailed;
            }

            Mutate(session => session with
            {
                CreatedProfiles = [.. session.CreatedProfiles, .. result.CreatedProfiles],
                Albums = albumId is { } id
                    ? new Dictionary<string, Guid>(session.Albums) { [AlbumKeyOf(item.Fields)] = id }
                    : session.Albums,
            });
            return null;
        }
        finally
        {
            if (!isSaved)
            {
                // Kapak yazılırken hata çıksa da kaydı olmayan şarkı dosyası geride kalmaz.
                _store.Delete(item.MediaId);
                _artwork.Delete(item.ArtworkId);
                _lyrics.Delete(item.SongId);
            }

            _saveLock.Release();
        }
    }

    /// <returns>Var olan veya yeni albümün kimliği; albüm bilgisi yoksa <c>null</c> (bağımsız Single).</returns>
    private Guid? FindAlbum(ImportFields fields)
    {
        if (string.IsNullOrWhiteSpace(fields.Album))
        {
            return null;
        }

        if (Session!.Albums.TryGetValue(AlbumKeyOf(fields), out var known))
        {
            return known;
        }

        if (fields.AlbumId is { } chosen && library.Current.Albums.Any(album => album.Id == chosen))
        {
            return chosen;
        }

        // Kütüphanede aynı adlı albüm ancak aynı sanatçıya aitse kullanılır; "Greatest Hits" karışmasın.
        var current = library.Current;
        HashSet<Guid> artistIds = fields.ChosenArtists.TryGetValue(fields.PrimaryArtist, out var artistId)
            ? [artistId]
            : [.. LibraryQueries.FindArtistsByName(current, fields.PrimaryArtist).Select(artist => artist.Id)];
        var songsOfArtist = current.SongArtists
            .Where(relation => relation.Role == ArtistRole.Primary
                && relation.ArtistId != Artist.Unknown.Id && artistIds.Contains(relation.ArtistId))
            .Select(relation => relation.SongId)
            .ToHashSet();
        var existing = current.Albums.FirstOrDefault(album =>
            string.Equals(album.Title, fields.Album.Trim(), StringComparison.OrdinalIgnoreCase)
            && current.AlbumTracks.Any(track => track.AlbumId == album.Id && songsOfArtist.Contains(track.SongId)));
        return existing?.Id ?? Guid.NewGuid();
    }

    private static string AlbumKeyOf(ImportFields fields) =>
        $"{fields.Album.Trim()}\n{fields.AlbumKey.Trim()}".ToUpperInvariant();

    /// <summary>Kapak hatası şarkıyı durdurmaz; varsayılan görsel kullanılır.</summary>
    private Task<byte[]?> PrepareArtworkAsync(ImportItem item, CancellationToken cancellationToken) => Task.Run(() =>
    {
        try
        {
            var image = item.Fields.ArtworkPath is { } path ? File.ReadAllBytes(path) : reader.ReadArtwork(item.SourcePath);
            return image is null ? null : artworkProcessor.ToJpeg(image);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("import", exception);
            return null;
        }
    }, cancellationToken);

    /// <summary>Oturumda değişen albümlerin ortak ses düzeyini bütün parçalarıyla yeniden ölçer.</summary>
    private async Task UpdateAlbumGainsAsync()
    {
        foreach (var albumId in Session!.Albums.Values.Distinct())
        {
            var current = library.Current;
            var files = current.AlbumTracks
                .Where(track => track.AlbumId == albumId)
                .OrderBy(track => (track.DiscNumber, track.TrackNumber))
                .Select(track => current.Media.FirstOrDefault(media => media.SongId == track.SongId))
                .OfType<MediaAsset>()
                .Select(media => _store.Find(media.Id))
                .ToList();
            if (files.Count is > 0 and <= AlbumGainService.MaxTracks)
            {
                await library.SetAlbumGainAsync(albumId, await AlbumGainService.AnalyzeAsync(analyzer, files, _shutdown.Token));
            }
        }
    }

    private bool HasSpaceFor(long estimatedBytes)
    {
        try
        {
            return _store.AvailableBytes >= estimatedBytes + ReservedBytes;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("import", exception);
            return false;
        }
    }

    /// <summary>Kullanıcı dosyayı düzelttiyse yeniden denemede güncel hâli kabul edilir.</summary>
    private static ImportItem Refresh(ImportItem item)
    {
        var source = new FileInfo(item.SourcePath);
        return source.Exists
            ? item with { SourceSize = source.Length, SourceModifiedUtc = source.LastWriteTimeUtc }
            : item;
    }

    private HashSet<Guid> ImportedIds() =>
        [.. library.Current.Songs.Select(song => song.Id), .. library.Current.Trash.Select(item => item.Song.Id)];

    /// <summary>Oturumun planladığı ama kütüphaneye girmemiş dosyaları siler; başka dosyaya dokunmaz.</summary>
    private void DeleteLeftovers()
    {
        var audio = library.Current.AllMedia().Select(media => media.Id).ToHashSet();
        var artwork = library.Current.AllArtworkIds().ToHashSet();
        var songs = library.Current.Songs.Concat(library.Current.Trash.Select(item => item.Song)).Select(song => song.Id).ToHashSet();
        foreach (var item in Session!.Items)
        {
            if (!songs.Contains(item.SongId))
            {
                _lyrics.Delete(item.SongId);
            }

            if (!audio.Contains(item.MediaId))
            {
                _store.Delete(item.MediaId);
            }

            if (!artwork.Contains(item.ArtworkId))
            {
                _artwork.Delete(item.ArtworkId);
            }
        }
    }

    private async Task CloseSessionAsync()
    {
        try
        {
            await _store.Sessions.DeleteAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("import", exception);
            // Bitmiş oturum sonraki açılışta yeniden sonuç ekranı gösterir; veri etkilenmez.
        }

        Session = null;
        SetState(ImportState.Idle);
    }

    /// <summary>Yazılamayan oturum içe aktarmayı durdurmaz: çökme sonrası doğru durum kütüphaneden çıkarılır.</summary>
    private async Task<bool> TrySaveSessionAsync()
    {
        await _saveLock.WaitAsync(_shutdown.Token);
        try
        {
            await _store.Sessions.SaveAsync(Session!, _shutdown.Token);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("import", exception);
            return false;
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private void Update(Guid songId, Func<ImportItem, ImportItem> change) => Mutate(session => session with
    {
        Items = [.. session.Items.Select(item => item.SongId == songId ? change(item) : item)],
    });

    /// <summary>İki iş aynı anda biterse birinin sonucu diğerini ezmez.</summary>
    private void Mutate(Func<ImportSession, ImportSession> change)
    {
        lock (_stateLock)
        {
            Session = change(Session!);
        }
    }

    private void SetActive(ImportItem item, ImportStage stage, double progress, bool onlyIfActive = false)
    {
        // Geç gelen ilerleme bildirimi, biten işi yeniden "sürüyor" göstermemelidir.
        lock (_stateLock)
        {
            if (onlyIfActive && (!_active.TryGetValue(item.SongId, out var current) || current.Stage != stage))
            {
                return;
            }

            _active[item.SongId] = new ActiveImport(item.SongId, item.Fields.Title, stage, progress);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SetState(ImportState state)
    {
        State = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
