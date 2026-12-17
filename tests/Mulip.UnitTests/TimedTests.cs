namespace Mulip.UnitTests;

/// <summary>Süre ölçen testler, işlemciyi dolduran diğer testlerle aynı anda çalışmaz; ölçüm onların yükünü göstermesin.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimedTests
{
    public const string Name = "Süre ölçen testler";
}
