using Mulip.Application.Import;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <summary>
/// Albüme şarkı girip çıkınca ortak ses düzeyini (Album Gain) arka planda yeniden ölçer (Belge 01 §7.5).
/// Müzik dosyaları değişmez; ölçüm yapılamazsa albüm yalnız bu bilgi olmadan kalır.
/// </summary>
public sealed class AlbumGainService : IAsyncDisposable
{
    /// <summary>Windows komut satırı sınırı; daha uzun albümde Album Gain boş kalır.</summary>
    public const int MaxTracks = 80;

    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

    private readonly LibraryService _library;
    private readonly ImportService _import;
    private readonly ILoudnessAnalyzer _analyzer;
    private readonly IMediaStore _media;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly HashSet<Guid> _pending = [];
    private Dictionary<Guid, string>? _measured;
    private Task _run = Task.CompletedTask;

    public AlbumGainService(IWorkspace workspace, LibraryService library, ImportService import, ILoudnessAnalyzer analyzer)
    {
        _library = library;
        _import = import;
        _analyzer = analyzer;
        _media = workspace.Media;
        _library.Changed += OnLibraryChanged;
    }

    /// <summary>Süren ölçüm; testler bitmesini bekler.</summary>
    public Task Completion => _run;

    /// <summary>Uygulama kapanırken: yeni ölçüm başlamaz, süren ölçüm kesilir.</summary>
    public void Stop()
    {
        _library.Changed -= OnLibraryChanged;
        _shutdown.Cancel();
    }

    public async ValueTask DisposeAsync()
    {
        Stop();
        await _run;
        _shutdown.Dispose();
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        if (_library.State != LibraryState.Ready)
        {
            _measured = null;
            return;
        }

        var current = Signatures(_library.Current);

        // İçe aktarma kendi albümlerini sonunda kendisi ölçer; ilk yüklemede de eski ölçümler geçerlidir.
        if (_measured is { } before && _import.State is not (ImportState.Running or ImportState.Stopping))
        {
            _pending.UnionWith(current.Keys.Concat(before.Keys)
                .Where(id => current.GetValueOrDefault(id, "") != before.GetValueOrDefault(id, "")));
            if (_pending.Count > 0 && _run.IsCompleted)
            {
                _run = MeasureAsync();
            }
        }

        _measured = current;
    }

    private async Task MeasureAsync()
    {
        try
        {
            // Arka arkaya yapılan düzenlemeler tek ölçümde toplanır.
            await Task.Delay(Delay, _shutdown.Token);
            while (_pending.Count > 0)
            {
                var albumId = _pending.First();
                _pending.Remove(albumId);
                var files = FilesOf(_library.Current, albumId);
                var loudness = files.Count is > 0 and <= MaxTracks
                    ? await AnalyzeAsync(_analyzer, [.. files.Select(_media.Find)], _shutdown.Token)
                    : null;
                if (_library.Current.Albums.FirstOrDefault(album => album.Id == albumId) is { } album
                    && (album.AlbumGain, album.AlbumPeak) != (loudness?.Gain, loudness?.Peak))
                {
                    await _library.SetAlbumGainAsync(albumId, loudness);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Alan kapanıyor; albüm eski ölçümüyle kalır.
        }
    }

    /// <returns>Parçalardan biri eksikse <c>null</c>; eksik albümün düzeyi yanlış olurdu.</returns>
    internal static async Task<Loudness?> AnalyzeAsync(
        ILoudnessAnalyzer analyzer, IReadOnlyList<MediaInput?> files, CancellationToken cancellationToken) =>
        files.Contains(null) ? null : await analyzer.AnalyzeAsync([.. files.OfType<MediaInput>()], cancellationToken);

    private static Dictionary<Guid, string> Signatures(LibraryData library)
    {
        var index = LibraryIndex.Of(library);
        return library.Albums.ToDictionary(album => album.Id, album => string.Join(',', FilesOf(index, album.Id).Order()));
    }

    private static List<Guid> FilesOf(LibraryData library, Guid albumId) => FilesOf(LibraryIndex.Of(library), albumId);

    private static List<Guid> FilesOf(LibraryIndex index, Guid albumId) =>
        [.. index.TracksOfAlbum(albumId).Select(track => index.Media.GetValueOrDefault(track.SongId)?.Id).OfType<Guid>()];
}
