namespace Mulip.IntegrationTests;

/// <summary>Gerçek zamanlı testler, işlemciyi dolduran dönüştürme testleriyle aynı anda çalışmaz.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimedTests
{
    public const string Name = "Gerçek zamanlı testler";
}
