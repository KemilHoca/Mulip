namespace Mulip.Core.Listening;

public enum GoalPeriod
{
    Daily,
    Weekly,
    Monthly,
}

public enum GoalMetric
{
    Minutes,
    Plays,
    Artists,
}

/// <summary>Dinleme hedefi. Her dönem baştan sayılır.</summary>
public sealed record Goal
{
    public const int MaxTarget = 100_000;

    public required Guid Id { get; init; }

    public required GoalPeriod Period { get; init; }

    public required GoalMetric Metric { get; init; }

    public required int Target { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }

    public bool IsValid() => Id != Guid.Empty && Target is > 0 and <= MaxTarget && Enum.IsDefined(Period) && Enum.IsDefined(Metric);
}

/// <summary>Tamamlanan dönem; hedef sonradan değişse veya silinse de o günkü değeriyle kalır.</summary>
public sealed record GoalCompletion(Guid GoalId, DateOnly PeriodStart, DateTimeOffset CompletedAt, GoalPeriod Period, GoalMetric Metric, int Target);
