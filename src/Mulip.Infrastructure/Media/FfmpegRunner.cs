using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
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
public sealed class FfmpegRunner(FfmpegLocation location) : IDisposable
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

    /// <returns>Programın standart çıktısı ve hata çıktısı.</returns>
    /// <exception cref="MediaException">Program başlatılamadı, takıldı veya hata verdi.</exception>
    public async Task<(string Output, string Errors)> RunAsync(
        string program, IEnumerable<string> arguments, Action<TimeSpan>? onProgress, CancellationToken cancellationToken)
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

        process.StandardInput.Close();
        try
        {
            var errors = process.StandardError.ReadToEndAsync(stop.Token);
            var output = new StringBuilder();
            while (await process.StandardOutput.ReadLineAsync(stop.Token).ConfigureAwait(false) is { } line)
            {
                stall.CancelAfter(limit);
                if (onProgress is not null && TryReadProgress(line, out var position))
                {
                    onProgress(position);
                }
                else
                {
                    output.AppendLine(line);
                }
            }

            await process.WaitForExitAsync(stop.Token).ConfigureAwait(false);
            var errorText = await errors.ConfigureAwait(false);
            ThrowIfDisposed();
            return process.ExitCode == 0
                ? (output.ToString(), errorText)
                : throw new MediaException(ImportError.ConversionFailed, LastLine(errorText));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && !_isDisposed)
        {
            throw new MediaException(ImportError.ConversionFailed, "FFmpeg yanıt vermedi.");
        }
        finally
        {
            await StopAsync(process).ConfigureAwait(false);
            _running.TryRemove(process, out _);
        }
    }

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
