using Mulip.Application.Diagnostics;
using Mulip.Application.Library;
using Mulip.Application.Workspaces;

namespace Mulip.Application.Integrity;

/// <summary>
/// Veri bütünlüğü kontrolleri: her açılışta hafif, yedi günde bir ve yarım kalan işlemden sonra kapsamlı,
/// ayrıca kullanıcı isteyince tam kontrol. Yalnız güvenli onarım yapılır; sonuçlar raporlanır.
/// </summary>
public sealed class IntegrityService(IWorkspace workspace, LibraryService library, TimeProvider clock)
{
    private const int MaxReports = 50;
    private static readonly TimeSpan FullCheckInterval = TimeSpan.FromDays(7);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly CancellationTokenSource _stop = new();

    public IntegrityHistory History { get; private set; } = IntegrityHistory.Empty;

    public bool IsChecking { get; private set; }

    public event EventHandler? Changed;

    /// <summary>Kütüphane yüklendikten sonra çağrılır: açılış bulgularını kaydeder, zamanı geldiyse tam kontrol yapar.</summary>
    /// <returns>Kullanıcıya bildirilecek açılış bulguları.</returns>
    public async Task<IReadOnlyList<IntegrityFinding>> StartAsync(
        LibraryOpenReport opened, CancellationToken cancellationToken = default)
    {
        History = await workspace.IntegrityHistory.LoadAsync(cancellationToken);

        var findings = workspace.Inspector.TakeStartupFindings().Concat(LibraryFindings(opened)).ToList();
        if (findings.Count > 0)
        {
            await SaveReportAsync(IntegrityTrigger.Startup, isFullCheck: false, findings);
        }

        var wasInterrupted = findings.Any(finding => finding.Problem == IntegrityProblem.InterruptedOperation);
        var isDue = History.LastFullCheckAt is not { } last || clock.GetUtcNow() - last >= FullCheckInterval;
        if (wasInterrupted || isDue)
        {
            await CheckAsync(wasInterrupted ? IntegrityTrigger.AfterInterruption : IntegrityTrigger.Weekly, cancellationToken);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return findings;
    }

    /// <summary>
    /// Süren kontrolü durdurur ve bitmesini bekler. Yedekleme veya birleştirme sırasında yapılan kontrol, hazırlanan
    /// dosyaları sorun sanabilirdi. Hesap yeniden açılınca kontrol baştan yapılır.
    /// </summary>
    public async Task StopAsync()
    {
        await _stop.CancelAsync();
        await _lock.WaitAsync();
        _lock.Release();
    }

    /// <returns>Kontrol yapılabildiyse rapor; klasöre erişilemediyse veya kontrol durdurulduysa <c>null</c>.</returns>
    public async Task<IntegrityReport?> CheckAsync(IntegrityTrigger trigger, CancellationToken cancellationToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stop.Token);
        await _lock.WaitAsync(cancellationToken);
        IsChecking = true;
        Changed?.Invoke(this, EventArgs.Empty);
        try
        {
            var findings = new List<IntegrityFinding>(
                await Task.Run(() => workspace.Inspector.InspectAllAsync(linked.Token), linked.Token));
            if (library.State == LibraryState.Corrupt && findings.All(finding => !finding.NeedsAttention()))
            {
                findings.Add(new(IntegrityProblem.UnreadableLibrary, IntegrityAction.LeftUntouched, "library"));
            }

            return await SaveReportAsync(trigger, isFullCheck: true, findings);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            || (exception is OperationCanceledException && _stop.IsCancellationRequested))
        {
            return null;
        }
        finally
        {
            IsChecking = false;
            _lock.Release();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private static IEnumerable<IntegrityFinding> LibraryFindings(LibraryOpenReport opened)
    {
        if (opened.ReassignedSongs > 0)
        {
            yield return new(IntegrityProblem.MissingArtist, IntegrityAction.LinkedToUnknownArtist, $"{opened.ReassignedSongs}");
        }

        if (opened.State == LibraryState.Corrupt)
        {
            yield return new(IntegrityProblem.UnreadableLibrary, IntegrityAction.LeftUntouched, "library");
        }
    }

    private async Task<IntegrityReport> SaveReportAsync(
        IntegrityTrigger trigger, bool isFullCheck, IReadOnlyList<IntegrityFinding> findings)
    {
        var report = new IntegrityReport
        {
            Id = Guid.NewGuid(),
            At = clock.GetUtcNow(),
            Trigger = trigger,
            IsFullCheck = isFullCheck,
            Findings = findings,
        };
        var unresolved = findings.Where(finding => finding.NeedsAttention());
        History = new IntegrityHistory
        {
            LastFullCheckAt = isFullCheck ? report.At : History.LastFullCheckAt,

            // Tam kontrol bütün dosyaları gördüğü için listeyi yeniler; hafif kontrol yalnız ekler.
            OpenProblems = isFullCheck ? [.. unresolved] : [.. History.OpenProblems.Union(unresolved)],
            Reports = [report, .. History.Reports.Take(MaxReports - 1)],
        };

        try
        {
            await workspace.IntegrityHistory.SaveAsync(History);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("integrity", exception);
            // Rapor bu oturumda görünür; saklanamaması kontrol sonucunu değiştirmez.
        }

        return report;
    }
}
