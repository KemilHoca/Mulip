namespace Mulip.UnitTests;

/// <summary>Süre ölçen testler, işlemciyi dolduran diğer testlerle aynı anda çalışmaz; ölçüm onların yükünü göstermesin.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimedTests
{
    public const string Name = "Süre ölçen testler";

    /// <summary>Derleme sunucusu yavaştır ve başka testlerle paylaşılır; orada yalnız büyük gerilemeler yakalanır.</summary>
    public static long Limit(int milliseconds) => Environment.GetEnvironmentVariable("CI") == "true" ? milliseconds * 5L : milliseconds;
}
