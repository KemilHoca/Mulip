using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Mulip.Application.Diagnostics;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Diagnostics;

/// <summary>
/// <c>Logs/errors-{sürüm}.json</c>. Yeni sürüm ilk açıldığında eski sürümlerin günlükleri silinir. Hata metni bilerek
/// yazılmaz: .NET'in metinleri dosya yolu, dolayısıyla şarkı veya kişi adı içerebilir.
/// </summary>
public sealed class ErrorLog : IErrorLog
{
    public const int Limit = 200;

    private const int MaxFrames = 40;
    private const string Prefix = "errors-";

    private readonly Lock _lock = new();
    private readonly string _folder;
    private readonly string _version;
    private readonly TimeProvider _clock;

    public ErrorLog(string folder, string version, TimeProvider clock)
    {
        (_folder, _version, _clock) = (folder, version, clock);
        DeleteOldVersions();
    }

    public event EventHandler? Changed;

    private string FilePath => Path.Combine(_folder, $"{Prefix}{_version}.json");

    public IReadOnlyList<ErrorReport> Read()
    {
        lock (_lock)
        {
            return ReadCore();
        }
    }

    public void Write(string place, Exception exception)
    {
        try
        {
            lock (_lock)
            {
                var report = new ErrorReport(
                    _clock.GetUtcNow(), _version, $"{RuntimeInformation.OSDescription} {RuntimeInformation.ProcessArchitecture}",
                    place, [.. Chain(exception).Select(item => item.GetType().FullName ?? "?")], $"0x{exception.HResult:X8}", FramesOf(exception));
                var items = ReadCore();

                // Aynı hata saniyede bir yineleniyorsa günlüğü doldurmasın.
                items = items.FirstOrDefault() is { } last && IsSame(last, report)
                    ? [report with { Count = last.Count + 1 }, .. items.Skip(1)]
                    : [report, .. items.Take(Limit - 1)];
                Directory.CreateDirectory(_folder);
                var temporary = $"{FilePath}.tmp";
                File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(items, MulipJson.Options));
                File.Move(temporary, FilePath, overwrite: true);
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            // Günlük yazılamıyorsa asıl iş etkilenmez.
        }
    }

    public bool Clear()
    {
        try
        {
            lock (_lock)
            {
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }
            }

            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool IsSame(ErrorReport left, ErrorReport right) =>
        left.Place == right.Place && left.Code == right.Code && left.Types.SequenceEqual(right.Types) && left.Frames.SequenceEqual(right.Frames);

    private static IEnumerable<Exception> Chain(Exception exception)
    {
        for (var (current, depth) = ((Exception?)exception, 0); current is not null && depth < 10; current = current.InnerException, depth++)
        {
            yield return current;
        }
    }

    /// <summary>Yalnız sınıf ve metot adları; kaynak dosya yolu geliştiricinin klasör adını taşıyabileceği için alınmaz.</summary>
    private static IReadOnlyList<string> FramesOf(Exception exception) =>
    [
        .. Chain(exception).Reverse().SelectMany(item => new StackTrace(item, fNeedFileInfo: false).GetFrames())
            .Select(frame => frame.GetMethod()).OfType<MethodBase>()
            .Select(method => $"{method.DeclaringType?.FullName}.{method.Name}")
            .Take(MaxFrames),
    ];

    private IReadOnlyList<ErrorReport> ReadCore()
    {
        try
        {
            return JsonSerializer.Deserialize<IReadOnlyList<ErrorReport>>(File.ReadAllBytes(FilePath), MulipJson.Options) ?? [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }

    private void DeleteOldVersions()
    {
        try
        {
            if (Directory.Exists(_folder))
            {
                foreach (var file in Directory.GetFiles(_folder, $"{Prefix}*.json").Where(file => file != FilePath))
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Sonraki açılışta yeniden denenir.
        }
    }
}
