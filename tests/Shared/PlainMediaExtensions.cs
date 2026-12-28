using Mulip.Application.Import;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Infrastructure.Media;

namespace Mulip.Tests.Shared;

/// <summary>Düz dosyayla çalışan testler için yol kullanan kısaltmalar; şifreli hesapta yol yoktur.</summary>
internal static class PlainMediaExtensions
{
    public static string CreateWorkFile(this IMediaStore store, string extension) => ((FileWork)store.CreateWork(extension)).Path;

    public static void Commit(this IMediaStore store, string work, Guid id, string extension) => store.Commit(new FileWork(work), id, extension);

    public static string PathOf(this IMediaStore store, Guid id) =>
        store is DemoMediaStore folder ? folder.PathOf(id) : store.Find(id)?.Path ?? throw new FileNotFoundException($"{id}");

    public static Task<ConvertedAudio> ConvertAsync(
        this IAudioConverter converter, string source, string target, IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
        converter.ConvertAsync(source, new FileWork(target), progress, cancellationToken);

    public static Task<VideoInfo> ConvertAsync(
        this IVideoConverter converter, string source, string target, IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
        converter.ConvertAsync(source, new FileWork(target), progress, cancellationToken);

    public static Task<Loudness?> AnalyzeAsync(
        this ILoudnessAnalyzer analyzer, IReadOnlyList<string> files, CancellationToken cancellationToken = default) =>
        analyzer.AnalyzeAsync([.. files.Select(MediaInput.File)], cancellationToken);
}
