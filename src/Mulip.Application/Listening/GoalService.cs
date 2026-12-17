using Mulip.Application.Diagnostics;
using Mulip.Application.Storage;
using Mulip.Core.Listening;

namespace Mulip.Application.Listening;

/// <param name="Notified">İçinde bulunulan dönemde bildirilenler; hedef geçmişi sıfırlanınca aynı bildirim yinelenmesin.</param>
public sealed record GoalBook(
    IReadOnlyList<Goal> Goals, IReadOnlyList<GoalCompletion> Completions, IReadOnlyList<GoalNotice> Notified)
{
    public static GoalBook Empty { get; } = new([], [], []);

    /// <summary>Silinen hedeflerin izi; eski bir yedek birleştirilirse geri gelmesinler.</summary>
    public IReadOnlyList<DeletedGoal> Deleted { get; init; } = [];

    /// <summary>Hedef geçmişinin en son sıfırlandığı an; yedekteki daha eski tamamlanmalar eklenmez.</summary>
    public DateTimeOffset? CompletionsClearedAt { get; init; }

    public bool IsValid() => this is { Goals: not null, Completions: not null, Notified: not null, Deleted: not null } && Goals.All(goal => goal?.IsValid() == true);
}

public sealed record DeletedGoal(Guid GoalId, DateTimeOffset DeletedAt);

public sealed record GoalNotice(Guid GoalId, DateOnly PeriodStart);

public sealed record GoalProgress(Goal Goal, double Value)
{
    public double Ratio => Math.Min(1, Value / Goal.Target);

    public bool IsDone => Value >= Goal.Target;
}

/// <summary>Hedefler ve tamamlanan dönemler. İlerleme geçmişten hesaplanır; istatistik sıfırlama hedefi etkilemez.</summary>
public sealed class GoalService(IDocumentStore store, ListeningHistory history, TimeProvider clock, Func<DayOfWeek> firstDayOfWeek)
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private GoalBook _book = GoalBook.Empty;
    private bool _canSave;

    public IReadOnlyList<Goal> Goals => _book.Goals;

    /// <summary>En yeni tamamlanan başta.</summary>
    public IReadOnlyList<GoalCompletion> Completions => [.. _book.Completions.OrderByDescending(item => item.CompletedAt)];

    public event EventHandler? Changed;

    /// <summary>Dönem içinde bir kez bildirilir.</summary>
    public event EventHandler<Goal>? Completed;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var book = await store.ReadAsync<GoalBook>(DocumentNames.Goals, cancellationToken) ?? GoalBook.Empty;
            _book = book.IsValid()
                ? book
                : throw new InvalidDataException(DocumentNames.Goals);
            _canSave = true;
        }
        catch (InvalidDataException)
        {
            await store.PreserveAsync(DocumentNames.Goals);
            (_book, _canSave) = (GoalBook.Empty, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("goals", exception);
            // Okunamayan dosyanın üzerine yazılmaz.
            (_book, _canSave) = (GoalBook.Empty, false);
        }

        history.Changed -= OnHistoryChanged;
        history.Changed += OnHistoryChanged;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public GoalProgress ProgressOf(Goal goal)
    {
        var start = StartOf(goal.Period);
        var totals = ListeningStatistics.TotalsOf(EventsSince(start));
        return new(goal, goal.Metric switch
        {
            GoalMetric.Minutes => Math.Floor(totals.Time.TotalMinutes),
            GoalMetric.Plays => totals.Plays,
            _ => totals.Artists,
        });
    }

    /// <returns>Kaydedilemediyse <c>false</c>.</returns>
    public Task<bool> AddAsync(GoalPeriod period, GoalMetric metric, int target)
    {
        var now = clock.GetUtcNow();
        var goal = new Goal { Id = Guid.NewGuid(), Period = period, Metric = metric, Target = target, CreatedAt = now, LastModifiedAt = now };
        return goal.IsValid() ? ChangeAsync(book => book with { Goals = [.. book.Goals, goal] }) : Task.FromResult(false);
    }

    public Task<bool> UpdateAsync(Guid id, GoalPeriod period, GoalMetric metric, int target) => ChangeAsync(book => book with
    {
        Goals = [.. book.Goals.Select(goal => goal.Id == id
            ? goal with { Period = period, Metric = metric, Target = Math.Clamp(target, 1, Goal.MaxTarget), LastModifiedAt = clock.GetUtcNow() }
            : goal)],
    });

    /// <summary>Tamamlanmış dönemleri geçmişte kalır.</summary>
    public Task<bool> RemoveAsync(Guid id) => ChangeAsync(book => book with
    {
        Goals = [.. book.Goals.Where(goal => goal.Id != id)],
        Deleted = [.. book.Deleted.Where(item => item.GoalId != id), new DeletedGoal(id, clock.GetUtcNow())],
    });

    public Task<bool> ClearCompletionsAsync() => ChangeAsync(book => book with { Completions = [], CompletionsClearedAt = clock.GetUtcNow() });

    public Task ReplaceAllAsync(GoalBook book) => ChangeAsync(_ => book, checks: false);

    private IEnumerable<ListeningEvent> EventsSince(DateOnly start)
    {
        // Olaylar zamana göre sıralıdır; sondan geriye yalnız dönemin kendisi okunur.
        var zone = clock.LocalTimeZone;
        for (var i = history.Events.Count - 1; i >= 0 && history.Events[i].DayIn(zone) >= start; i--)
        {
            yield return history.Events[i];
        }
    }

    private DateOnly StartOf(GoalPeriod period) => ListeningStatistics.StartOf(
        period switch { GoalPeriod.Daily => StatisticsStep.Day, GoalPeriod.Weekly => StatisticsStep.Week, _ => StatisticsStep.Month },
        DateOnly.FromDateTime(clock.GetLocalNow().DateTime), firstDayOfWeek());

    private void OnHistoryChanged(object? sender, EventArgs e) => _ = CheckAsync();

    private async Task CheckAsync()
    {
        var done = Goals.Where(goal => ProgressOf(goal).IsDone && !_book.Notified.Contains(new GoalNotice(goal.Id, StartOf(goal.Period)))).ToList();
        if (done.Count > 0)
        {
            var now = clock.GetUtcNow();
            await ChangeAsync(book => book with
            {
                Completions = [.. book.Completions, .. done.Select(goal => new GoalCompletion(goal.Id, StartOf(goal.Period), now, goal.Period, goal.Metric, goal.Target))],
                Notified =
                [
                    // Geçmiş dönemlerin bildirimi artık gerekmez.
                    .. book.Notified.Where(notice => book.Goals.Any(goal => goal.Id == notice.GoalId && StartOf(goal.Period) == notice.PeriodStart)),
                    .. done.Select(goal => new GoalNotice(goal.Id, StartOf(goal.Period))),
                ],
            }, checks: false);
            done.ForEach(goal => Completed?.Invoke(this, goal));
        }
        else
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task<bool> ChangeAsync(Func<GoalBook, GoalBook> change, bool checks = true)
    {
        await _lock.WaitAsync();
        try
        {
            var before = _book;
            _book = change(_book);
            if (!_canSave)
            {
                _book = before;
                return false;
            }

            try
            {
                await store.SaveAsync(DocumentNames.Goals, _book);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Errors.Report("goals", exception);
                _book = before;
                return false;
            }
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        if (checks)
        {
            await CheckAsync();
        }

        return true;
    }
}
