using System.Globalization;
using Avalonia.Platform;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Demo;
using Mulip.Application.Diagnostics;
using Mulip.Application.Export;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Lyrics;
using Mulip.Application.Mix;
using Mulip.Application.Notifications;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Search;
using Mulip.Application.Security;
using Mulip.Application.Storage;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.PlainAccounts;
using Mulip.Infrastructure.PlainAccounts.Backup;
using Mulip.Infrastructure.Audio;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Demo;
using Mulip.Infrastructure.Diagnostics;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Preferences;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Videos;
using Mulip.Infrastructure.Workspaces;
using Mulip.Platform;

namespace Mulip.Desktop.Composition;

/// <summary>
/// Composition root: sözleşmelerin (ör. <see cref="ILibraryRepository"/>) hangi somut sınıfla
/// çalışacağı yalnız burada belirlenir.
/// </summary>
public static class ServiceRegistration
{
    public static IServiceCollection AddMulip(
        this IServiceCollection services, MulipDataPaths paths, CultureInfo systemCulture)
    {
        // Uygulama boyunca tek: hesaplar, dil, pencere.
        services.AddSingleton(paths);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(_ => PlatformServices.CreateSecureKeyStore(paths.DeviceDirectory));
        services.AddSingleton(_ => PlatformServices.CreateBootIdentity());
        services.AddSingleton<IAccountVaults, AccountVaults>();
        services.AddSingleton<IAccountRegistry, JsonAccountRegistry>();
        services.AddSingleton<AccountService>();
        services.AddSingleton<IAccountBackups, AccountBackups>();
        services.AddSingleton<IPlainAccounts, PlainAccounts>();
        services.AddSingleton<IPlainBackups, PlainBackups>();
        services.AddSingleton<BackupService>();
        services.AddSingleton<BackupFlow>();
        services.AddSingleton<AccountFlow>();
        services.AddSingleton(_ => new WelcomePreferences(
            new PreferencesService(new JsonPreferencesStore(paths.WelcomeSettingsFile), TimeProvider.System)));
        services.AddSingleton(_ => FfmpegLocation.Find(AppContext.BaseDirectory));
        services.AddSingleton<IMediaToolchain>(provider => provider.GetRequiredService<FfmpegLocation>());
        services.AddSingleton<FfmpegRunner>();
        services.AddSingleton<IMediaReader, MediaReader>();
        services.AddSingleton<IAudioConverter, AudioConverter>();
        services.AddSingleton<IAudioExporter, AudioExporter>();
        services.AddSingleton<ILoudnessAnalyzer, LoudnessAnalyzer>();
        services.AddSingleton<IArtworkProcessor, ArtworkProcessor>();
        services.AddSingleton<IVideoConverter, VideoConverter>();
        services.AddSingleton<IVideoPlayerFactory, VideoPlayerFactory>();
        services.AddSingleton<ImportScanner>();
        services.AddSingleton<IReportRenderer>(_ => new ReportRenderer(isBold => AssetLoader.Open(
            new Uri($"avares://Mulip.Desktop/Assets/Fonts/PlusJakartaSans-{(isBold ? "SemiBold" : "Regular")}.ttf"))));
        services.AddSingleton<IDemoMedia, EmbeddedDemoMedia>();
        services.AddSingleton(provider => PlaybackEngineFactory.Create(
            provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<FfmpegRunner>()));
        services.AddSingleton<Func<IWorkspace>>(_ => () => new DemoWorkspace(paths));

        services.AddSingleton(new LocalizationService(systemCulture));
        services.AddSingleton<ThemeService>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<NotificationService>();
        services.AddSingleton<IFilePicker, FilePicker>();
        services.AddSingleton<IInterfaceSounds, InterfaceSounds>();
        services.AddSingleton<IErrorLog>(_ => new ErrorLog(paths.LogsDirectory, AppInfo.Version, TimeProvider.System));
        services.AddSingleton(_ => new WindowPlacementService(new JsonDocumentStore(paths.RootDirectory)));
        services.AddSingleton<HintOptions>();
        services.AddSingleton<IExternalLinks, ExternalLinks>();
        services.AddSingleton<WorkspaceHost>();
        services.AddSingleton(_ => PlatformServices.CreateMediaControls());
        services.AddSingleton(_ => PlatformServices.CreatePowerEvents());
        services.AddSingleton<SystemIntegration>();
        services.AddSingleton<WelcomeViewModel>();
        services.AddSingleton<MainViewModel>();

        // Açılan her çalışma alanı için yeniden kurulur, kapanınca bırakılır.
        services.AddScoped<CurrentWorkspace>();
        services.AddScoped<IWorkspace>(provider => new ScopedWorkspace(provider.GetRequiredService<CurrentWorkspace>().Value));
        services.AddScoped<ILibraryRepository>(provider => provider.GetRequiredService<IWorkspace>().Library);
        services.AddScoped<IPreferencesStore>(provider => provider.GetRequiredService<IWorkspace>().Preferences);
        services.AddScoped<IDemoWorkspaceMarker, DemoWorkspaceMarker>();
        services.AddScoped<PreferencesService>();
        services.AddScoped(provider =>
        {
            // Tercihler önceden alınır: kütüphane yüklenirken hesap kilitlenirse kapanmış kapsamdan istenmez.
            var (workspace, preferences) = (provider.GetRequiredService<IWorkspace>(), provider.GetRequiredService<PreferencesService>());
            return new LibraryService(
                provider.GetRequiredService<ILibraryRepository>(),
                provider.GetRequiredService<TimeProvider>(),
                workspace.Media,
                workspace.Artwork,
                () => preferences.Current.TrashRetentionDays,
                workspace.Lyrics,
                workspace.Videos,
                provider.GetRequiredService<OperationLog>());
        });
        services.AddScoped(provider => new OperationLog(
            provider.GetRequiredService<IWorkspace>().Documents, provider.GetRequiredService<TimeProvider>()));
        services.AddScoped(provider => new NotificationLog(
            provider.GetRequiredService<IWorkspace>().Documents, provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<ImportService>();
        services.AddScoped<IntegrityService>();
        services.AddScoped<DemoWorkspaceService>();
        services.AddScoped<NavigationService>();
        services.AddScoped<DemoResetFlow>();
        services.AddScoped(provider => new PlaybackService(
            provider.GetRequiredService<IWorkspace>(),
            provider.GetRequiredService<LibraryService>(),
            provider.GetRequiredService<IPlaybackEngine>(),
            provider.GetRequiredService<PreferencesService>(),
            provider.GetRequiredService<TimeProvider>(),
            Random.Shared,
            provider.GetRequiredService<ListeningHistory>(),
            provider.GetRequiredService<MixService>()));
        services.AddScoped(provider => new ListeningHistory(provider.GetRequiredService<IWorkspace>().Documents));
        services.AddScoped<ListeningInsights>();
        services.AddScoped(provider => new GoalService(
            provider.GetRequiredService<IWorkspace>().Documents,
            provider.GetRequiredService<ListeningHistory>(),
            provider.GetRequiredService<TimeProvider>(),
            () => CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek));
        services.AddScoped(provider => new MixService(
            provider.GetRequiredService<IWorkspace>().Documents,
            provider.GetRequiredService<ListeningHistory>(),
            provider.GetRequiredService<LibraryService>(),
            provider.GetRequiredService<TimeProvider>(),
            Random.Shared));
        services.AddScoped<LyricsIndex>();
        services.AddScoped<WorkspaceData>();
        services.AddScoped<ArtworkService>();
        services.AddScoped<AlbumGainService>();
        services.AddScoped<LyricsService>();
        services.AddScoped<VideoImportService>();
        services.AddScoped<LibraryRunner>();
        services.AddScoped<LyricsActions>();
        services.AddScoped<FirstMediaNotice>();
        services.AddScoped<VideoActions>();
        services.AddScoped<MusicExportService>();
        services.AddScoped<MusicExportActions>();
        services.AddScoped<SongActions>();
        services.AddScoped<CollectionActions>();
        services.AddScoped<CollectionPageViewModel>();
        services.AddScoped<FavoritesViewModel>();
        services.AddScoped<HomeShelves>();
        services.AddScoped<HomeViewModel>();
        services.AddScoped<ShelfPageViewModel>();
        services.AddScoped<SearchViewModel>();
        services.AddScoped<StatisticsViewModel>();
        services.AddScoped<MixViewModel>();
        services.AddScoped<HistoryViewModel>();
        services.AddScoped<ArtistViewModel>();
        services.AddScoped<CollectionViewModel>();
        services.AddScoped<SongPageViewModel>();
        services.AddScoped<GenreSettingsViewModel>();
        services.AddScoped<LyricsViewModel>();
        services.AddScoped<VideoPlayerViewModel>();
        services.AddScoped<VideosViewModel>();
        services.AddScoped<CanvasViewModel>();
        services.AddScoped<PlayingArtistViewModel>();
        services.AddScoped<SidePanelSettingsViewModel>();
        services.AddScoped<PlayerViewModel>();
        services.AddScoped<LibraryViewModel>();
        services.AddScoped<ImportViewModel>();
        services.AddScoped<TrashViewModel>();
        services.AddScoped<AccountSettingsViewModel>();
        services.AddScoped<IntegrityViewModel>();
        services.AddScoped<StorageUsageViewModel>();
        services.AddScoped<OperationHistoryViewModel>();
        services.AddScoped<ListeningSettingsViewModel>();
        services.AddScoped<AppearanceViewModel>();
        services.AddScoped<NotificationSettingsViewModel>();
        services.AddScoped<ErrorReportsViewModel>();
        services.AddScoped<SettingsViewModel>();
        services.AddScoped<HelpViewModel>();
        services.AddScoped<AboutViewModel>();
        services.AddScoped<HintsViewModel>();
        services.AddScoped<ShellViewModel>();

        return services;
    }

    /// <summary>
    /// DI, kendi ürettiği nesneleri kapsamla birlikte kapatır. Hesabın kapanışını
    /// <see cref="WorkspaceHost"/> yönettiği için kapsam onu doğrudan sahiplenmez.
    /// </summary>
    private sealed class ScopedWorkspace(IWorkspace inner) : IWorkspace
    {
        public bool IsDemo => inner.IsDemo;

        public ILibraryRepository Library => inner.Library;

        public IPreferencesStore Preferences => inner.Preferences;

        public IMediaStore Media => inner.Media;

        public IFileStore Artwork => inner.Artwork;

        public IFileStore Lyrics => inner.Lyrics;

        public IVideoStore Videos => inner.Videos;

        public IPlaybackStateStore PlaybackState => inner.PlaybackState;

        public IDocumentStore Documents => inner.Documents;

        public IWorkspaceInspector Inspector => inner.Inspector;

        public IIntegrityStore IntegrityHistory => inner.IntegrityHistory;

        public bool Contains(string path) => inner.Contains(path);
    }
}
