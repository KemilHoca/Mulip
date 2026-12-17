using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <param name="Details">Süre, çözünürlük ve boyut.</param>
/// <param name="Songs">Bağlı şarkıların adları.</param>
public sealed record VideoRow(Guid Id, string Title, string Details, string Songs, string Description, ArtworkSource? Poster);

/// <summary>Süren veya biten video aktarımı.</summary>
public sealed record VideoImportRow(Guid Id, string Name, string Status, double Progress, bool IsActive, bool IsFailed);

/// <summary>Videolar sayfası: ekleme, aktarım durumu, düzenleme ve silme.</summary>
public sealed partial class VideosViewModel : LibraryPageViewModel
{
    private readonly IWorkspace _workspace;
    private readonly VideoImportService _import;
    private readonly VideoActions _actions;
    private readonly VideoPlayerViewModel _player;

    public VideosViewModel(
        LibraryService library, LocalizationService localization, IWorkspace workspace, VideoImportService import,
        VideoActions actions, VideoPlayerViewModel player)
        : base(library, localization)
    {
        _workspace = workspace;
        _import = import;
        _actions = actions;
        _player = player;
        _import.Changed += OnImportChanged;
        if (IsSupported)
        {
            _ = FindEncoderAsync();
        }
    }

    public bool IsSupported => _import.IsSupported;

    /// <summary>Linux'ta ekran kartının kodlayıcısı yoksa ekleme kapalıdır ve nedeni yazar.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial bool HasNoEncoder { get; private set; }

    private bool CanAdd => IsSupported && !HasNoEncoder;

    [ObservableProperty]
    public partial IReadOnlyList<VideoRow> Videos { get; private set; } = [];

    [ObservableProperty]
    public partial string? SearchText { get; set; } = "";

    public bool IsEmpty => IsSupported && Library.Current.Videos.Count == 0 && Imports.Count == 0;

    public bool HasNoResults => Library.Current.Videos.Count > 0 && Videos.Count == 0;

    public IReadOnlyList<VideoImportRow> Imports =>
    [
        .. _import.Items.Where(item => item.Status != VideoImportStatus.Done).Select(item => new VideoImportRow(
            item.Id, item.FileName,
            item.Error is { } error ? Localization.DescribeVideoError(error)
                : item.Status == VideoImportStatus.Converting ? Localization.Format("Video_Converting", (int)(item.Progress * 100))
                : Localization[$"Video_{item.Status}"],
            item.Progress * 100, item.IsActive, item.Status == VideoImportStatus.Failed)),
    ];

    public bool HasFinishedImports => _import.Items.Any(item => item.Status is VideoImportStatus.Failed or VideoImportStatus.Canceled);

    public override void Dispose()
    {
        _import.Changed -= OnImportChanged;
        base.Dispose();
    }

    protected override void Update() => Videos = Videos.Keep(
    [
        .. Library.Current.Videos.OrderByDescending(video => video.AddedAt)
            .Select(video => new VideoRow(
                video.Id, video.Title, Describe(video.Info),
                string.Join(", ", Index.SongsOfVideo(video.Id).Select(relation => Index.Songs[relation.SongId].Title)),
                video.Description, ArtworkSource.From(_workspace.Artwork, video.PosterId)))
            .Where(row => LibraryQueries.NameContains(row.Title, SearchText) || LibraryQueries.NameContains(row.Songs, SearchText)),
    ]);

    partial void OnSearchTextChanged(string? value) => Refresh();

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private Task AddAsync() => _actions.AddAsync([]);

    [RelayCommand]
    private void Play(VideoRow row) => _player.Open(row.Id, songId: null);

    [RelayCommand]
    private Task EditAsync(VideoRow row) => _actions.EditAsync(row.Id);

    [RelayCommand]
    private Task DeleteAsync(VideoRow row) => _actions.DeleteAsync(row.Id);

    [RelayCommand]
    private void CancelImport(VideoImportRow row) => _import.Cancel(row.Id);

    [RelayCommand]
    private void ClearImports() => _import.ClearFinished();

    private async Task FindEncoderAsync() => HasNoEncoder = !await _actions.CanEncodeAsync();

    private string Describe(VideoInfo info)
    {
        var time = info.Duration.ToString(info.Duration.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
        return $"{time} · {info.Width}×{info.Height} · {Localization.Format("Video_Size", info.SizeBytes / 1048576.0)}";
    }

    private void OnImportChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(Imports));
        OnPropertyChanged(nameof(HasFinishedImports));
        OnPropertyChanged(nameof(IsEmpty));
    }
}

/// <summary>Videonun ortak başlığı, açıklaması ve bağlı şarkıları.</summary>
public sealed partial class VideoFormViewModel : DialogViewModel
{
    private readonly LocalizationService _localization;
    private readonly Func<string, string, IReadOnlyList<Guid>, Task<LibraryResult>> _save;

    public VideoFormViewModel(
        LibraryData library, Video video, LocalizationService localization,
        Func<string, string, IReadOnlyList<Guid>, Task<LibraryResult>> save)
        : base(localization["Video_EditTitle"])
    {
        _localization = localization;
        _save = save;
        Name = video.Title;
        Description = video.Description;
        var index = LibraryIndex.Of(library);
        var options = library.Songs
            .Select(song => new ProfileOption(new(song.Id, song.Title), $"{song.Title} — {localization.NameOf(index.PrimaryArtistOf(song.Id))}"))
            .OrderBy(option => option.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
        var linked = index.SongsOfVideo(video.Id).Select(relation => relation.SongId).ToHashSet();
        Songs = new(localization["Video_Songs"], options, options.Where(option => linked.Contains(option.Profile.Id!.Value)),
            localization, isMultiple: true, allowsNew: false);
    }

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial string? Description { get; set; }

    public ProfilePickerViewModel Songs { get; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private async Task SaveAsync()
    {
        Songs.Commit();
        var result = await _save(Name ?? "", Description ?? "", [.. Songs.Profiles.Select(profile => profile.Id).OfType<Guid>()]);
        Error = result.Succeeded ? null : _localization[$"Error_{result.Error}"];
        if (result.Succeeded)
        {
            Close(accepted: true);
        }
    }
}
