using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Mulip.Application.Import;

namespace Mulip.Infrastructure.Media;

/// <summary>FFmpeg programlarının yeri. PATH'teki bilinmeyen bir FFmpeg bilerek kullanılmaz.</summary>
public sealed class FfmpegLocation : IMediaToolchain
{
    private static readonly string Suffix = OperatingSystem.IsWindows() ? ".exe" : "";

    public FfmpegLocation(string? folder) => Folder = folder;

    public string? Folder { get; }

    public bool IsAvailable => Folder is not null && File.Exists(PathOf("ffmpeg")) && File.Exists(PathOf("ffprobe"));

    /// <summary>Geliştirmede kullanılan klasör; her sistemin programı ayrı yerdedir.</summary>
    private static readonly string DevelopmentFolder =
        OperatingSystem.IsWindows() ? "bin" : OperatingSystem.IsMacOS() ? "bin-macos" : "bin-linux";

    /// <summary>Yayında uygulamanın yanındaki <c>ffmpeg</c>, geliştirmede depodaki <c>tools/ffmpeg</c> klasörü.</summary>
    public static FfmpegLocation Find(string applicationFolder)
    {
        var bundled = new FfmpegLocation(Path.Combine(applicationFolder, "ffmpeg"));
        if (bundled.IsAvailable)
        {
            return bundled;
        }

        for (var folder = new DirectoryInfo(applicationFolder); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Mulip.sln")))
            {
                return new FfmpegLocation(Path.Combine(folder.FullName, "tools", "ffmpeg", DevelopmentFolder));
            }
        }

        return new FfmpegLocation(null);
    }

    public string PathOf(string program) => Path.Combine(Folder ?? "", program + Suffix);
}

/// <summary>
/// FFmpeg'i ayrı süreçte çalıştırır. Argümanlar tek tek verilir (kabuk komutu kurulmaz). Yalnız yerel dosya ve
/// beklenen kapsayıcılar açılır: ".mp3" adı verilmiş bir çalma listesi başka dosyalara veya ağa erişemez.
/// </summary>
public sealed partial class FfmpegRunner(FfmpegLocation location) : IDisposable
{
    private readonly ConcurrentDictionary<Process, byte> _running = [];
    private volatile bool _isDisposed;

    /// <summary>İlerleme bu süre durursa süreç takılmış sayılır.</summary>
    private static readonly TimeSpan StallLimit = TimeSpan.FromMinutes(2);

    /// <summary>İlerleme bildirmeyen işlerin (ör. özet hesaplama) toplam süresi.</summary>
    private static readonly TimeSpan SilentLimit = TimeSpan.FromMinutes(20);

    public const string AudioFormats = "mp3,wav,w64,flac,mov,mp4,m4a,ogg,asf,aac";
    public const string VideoFormats = "mov,mp4,m4a,matroska,webm,avi,asf,mpeg,mpegts,mpegvideo,flv";

    /// <summary>İçe aktarmada müzik dosyası veya sesi alınacak video.</summary>
    public const string SourceFormats = $"{AudioFormats},matroska,webm,avi,mpeg,mpegts,mpegvideo,flv";

    public static IEnumerable<string> Input(string path, string formats) =>
        ["-protocol_whitelist", "file", "-format_whitelist", formats, "-i", $"file:{path}"];

    /// <summary>Şifreli içeriğin yolu yoktur; Mulip onu çözerken standart girdiye yazar.</summary>
    internal static IEnumerable<string> Input(MediaInput input, string formats) => input.Path is { } path
        ? Input(path, formats)
        : ["-protocol_whitelist", "pipe", "-format_whitelist", formats, "-i", "pipe:0"];

    /// <returns>Programın standart çıktısı ve hata çıktısı.</returns>
    /// <exception cref="MediaException">Program başlatılamadı, takıldı veya hata verdi.</exception>
    public Task<(string Output, string Errors)> RunAsync(
        string program, IEnumerable<string> arguments, Action<TimeSpan>? onProgress, CancellationToken cancellationToken) =>
        RunAsync(program, arguments, feed: null, receive: null, onProgress, cancellationToken);

    /// <param name="input"><see cref="Input(MediaInput, string)"/> ile verilen kaynak.</param>
    /// <exception cref="MediaException">Program başlatılamadı, takıldı, hata verdi veya kaynak okunamadı.</exception>
    internal Task<(string Output, string Errors)> RunAsync(
        string program, IEnumerable<string> arguments, MediaInput input, Action<TimeSpan>? onProgress, CancellationToken cancellationToken,
        Action<Stream>? receive = null) =>
        RunAsync(program, arguments, FeedOf(input), receive, onProgress, cancellationToken);

    /// <param name="feed">Standart girdiye yazar ve kaynağı okuyamazsa hatayı döndürür; girdi sonra kapatılır.</param>
    /// <param name="receive">
    /// Verilirse standart çıktının ham baytlarını okur; ilerleme o zaman <c>-progress pipe:2</c> ile hata çıktısından gelir.
    /// </param>
    internal async Task<(string Output, string Errors)> RunAsync(
        string program, IEnumerable<string> arguments, Func<Stream, Exception?>? feed, Action<Stream>? receive,
        Action<TimeSpan>? onProgress, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (!location.IsAvailable)
        {
            throw new MediaException(ImportError.ConversionFailed, "FFmpeg bulunamadı.");
        }

        using var process = Create(program, arguments);
        var limit = onProgress is null ? SilentLimit : StallLimit;
        using var stall = new CancellationTokenSource(limit);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stall.Token);
        try
        {
            process.Start();
            _running.TryAdd(process, 0);
        }
        catch (Win32Exception exception)
        {
            throw new MediaException(ImportError.ConversionFailed, "FFmpeg başlatılamadı.", exception);
        }

        var feeding = Task.FromResult<Exception?>(null);
        if (feed is null)
        {
            process.StandardInput.Close();
        }
        else
        {
            feeding = Task.Run(() => feed(process.StandardInput.BaseStream), CancellationToken.None);
        }

        try
        {
            var (output, errors) = (new StringBuilder(), new StringBuilder());
            var readingErrors = ReadLinesAsync(process.StandardError, errors, receive is null ? null : onProgress);
            if (receive is null)
            {
                await ReadLinesAsync(process.StandardOutput, output, onProgress).ConfigureAwait(false);
            }
            else
            {
                // Bekleyen okuma ancak süreç durunca biter.
                using var kill = stop.Token.Register(() => Kill(process));
                await Task.Run(() => receive(process.StandardOutput.BaseStream), CancellationToken.None).ConfigureAwait(false);
                stop.Token.ThrowIfCancellationRequested();
            }

            await process.WaitForExitAsync(stop.Token).ConfigureAwait(false);
            await readingErrors.ConfigureAwait(false);
            ThrowIfDisposed();
            if (await feeding.WaitAsync(stop.Token).ConfigureAwait(false) is { } failure)
            {
                throw new MediaException(ImportError.SourceUnreadable, "Dosya okunamadı.", failure);
            }

            return process.ExitCode == 0
                ? (output.ToString(), errors.ToString())
                : throw new MediaException(ImportError.ConversionFailed, LastLine(errors.ToString()));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && !_isDisposed)
        {
            throw new MediaException(ImportError.ConversionFailed, "FFmpeg yanıt vermedi.");
        }
        finally
        {
            await StopAsync(process).ConfigureAwait(false);

            // Süreç bitti; boruya yazan iş kaynağı bırakmadan çağırana dönülmez.
            await ((Task)feeding).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            _running.TryRemove(process, out _);
        }

        async Task ReadLinesAsync(StreamReader reader, StringBuilder lines, Action<TimeSpan>? progress)
        {
            while (await reader.ReadLineAsync(stop.Token).ConfigureAwait(false) is { } line)
            {
                stall.CancelAfter(limit);
                if (progress is null)
                {
                    lines.AppendLine(line);
                }
                else if (TryReadProgress(line, out var position))
                {
                    progress(position);
                }
                else if (!ProgressLine().IsMatch(line))
                {
                    lines.AppendLine(line);
                }
            }
        }
    }

    /// <returns>Yolu olan kaynak için <c>null</c>; onu FFmpeg kendisi açar.</returns>
    internal static Func<Stream, Exception?>? FeedOf(MediaInput input) => input.Path is not null
        ? null
        : target =>
        {
            Stream source;
            try
            {
                source = input.Open();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                target.Dispose();
                return exception;
            }

            using (source)
            {
                return PipeFeeder.Copy(source, target, () => false);
            }
        };

    /// <summary>İlerleme bildiriminin öteki satırları (ör. <c>bitrate= 192.0kbits/s</c>); hata iletisi sanılmamalıdır.</summary>
    [GeneratedRegex(@"^(frame|fps|stream_\d+_\d+_(q|psnr\w*)|bitrate|total_size|out_time(_ms|_us)?|dup_frames|drop_frames|speed|progress)=")]
    private static partial Regex ProgressLine();

    /// <summary>
    /// Çıktısı oynatılırken okunacak süreci başlatır. Çağıran okumayı bırakınca süreç bekler; işi bitince
    /// <see cref="Release"/> çağrılmalıdır.
    /// </summary>
    /// <exception cref="MediaException">Program yok veya başlatılamadı.</exception>
    /// <param name="keepsInput">Kaynağı çağıran, standart girdiye kendisi yazar.</param>
    internal Process Start(IEnumerable<string> arguments, bool keepsInput = false)
    {
        ThrowIfDisposed();
        if (!location.IsAvailable)
        {
            throw new MediaException(ImportError.ConversionFailed, "FFmpeg bulunamadı.");
        }

        var process = Create("ffmpeg", arguments);
        try
        {
            process.Start();
        }
        catch (Win32Exception exception)
        {
            process.Dispose();
            throw new MediaException(ImportError.ConversionFailed, "FFmpeg başlatılamadı.", exception);
        }

        _running.TryAdd(process, 0);
        if (!keepsInput)
        {
            process.StandardInput.Close();
        }

        // Hata çıktısı okunmazsa dolan boru süreci kilitler.
        process.ErrorDataReceived += (_, _) => { };
        process.BeginErrorReadLine();
        return process;
    }

    internal void Release(Process process)
    {
        _running.TryRemove(process, out _);
        Kill(process);
        process.Dispose();
    }

    /// <summary>Süreci durdurur ama boruları açık bırakır; onlara yazan iş parçacığı önce kendini bitirebilsin.</summary>
    internal void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
        {
            // Süreç kendiliğinden bitmiştir.
        }
    }

    /// <summary>Uygulama kapanırken arkada çalışan FFmpeg süreci bırakmaz.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        foreach (var process in _running.Keys)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
            {
                // Süreç bu arada bitmiş olabilir. Tam kapanırken Windows "erişim engellendi" der ve hata AggregateException olarak gelir.
            }
        }
    }

    private Process Create(string program, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(location.PathOf(program))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        if (OperatingSystem.IsLinux())
        {
            // FFmpeg'in kitaplıkları programın yanındadır; sistemdeki başka bir sürüm kullanılmaz.
            start.Environment["LD_LIBRARY_PATH"] = location.Folder;
        }

        return new Process { StartInfo = start };
    }

    /// <summary>Uygulama kapandığı için kesilen iş, dosyanın hatası değildir.</summary>
    private void ThrowIfDisposed()
    {
        if (_isDisposed)
        {
            throw new OperationCanceledException("Uygulama kapanıyor.");
        }
    }

    private static bool TryReadProgress(string line, out TimeSpan position)
    {
        const string Prefix = "out_time_us=";
        position = default;
        if (!line.StartsWith(Prefix, StringComparison.Ordinal)
            || !long.TryParse(line.AsSpan(Prefix.Length), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var microseconds))
        {
            return false;
        }

        position = TimeSpan.FromMicroseconds(Math.Max(0, microseconds));
        return true;
    }

    /// <summary>Yarım bırakılan süreç çıktı dosyasını tutmaya devam etmesin.</summary>
    private static async Task StopAsync(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException or TimeoutException)
        {
            // Süreç bu arada kendiliğinden bitmiş olabilir.
        }
    }

    /// <summary>Hata iletisinden dosya yolunu taşımayan son satır.</summary>
    private static string LastLine(string errors)
    {
        var line = errors.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "";
        return line.Contains("file:", StringComparison.Ordinal) ? "FFmpeg dosyayı işleyemedi." : line;
    }
}
