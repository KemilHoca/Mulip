namespace Mulip.UnitTests;

/// <summary>Her test için ayrı klasör; gerçek kullanıcı verisine dokunulmaz.</summary>
internal sealed class TemporaryDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
