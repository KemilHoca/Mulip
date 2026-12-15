namespace Mulip.Application.Demo;

/// <summary>Demo alanının daha önce kurulduğunu hatırlar; örnek veri bu sayede yalnız bir kez yazılır.</summary>
public interface IDemoWorkspaceMarker
{
    bool Exists();

    /// <exception cref="IOException">İşaret yazılamadı.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yok.</exception>
    Task CreateAsync(CancellationToken cancellationToken = default);
}
