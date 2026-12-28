using Mulip.Application.Import;
using Mulip.Application.Storage;

namespace Mulip.Infrastructure.Media;

/// <summary>Demo'nun ve şifresiz hesabın geçici dosyası; FFmpeg ona doğrudan yazar.</summary>
internal sealed class FileWork(string path) : IMediaWork
{
    public string Path => path;

    public MediaInput Content { get; } = MediaInput.File(path);

    public void Write(Stream source)
    {
        using var target = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        source.CopyTo(target);
    }

    public void Patch(long offset, byte[] bytes)
    {
        using var target = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
        target.Position = offset;
        target.Write(bytes);
    }

    public async ValueTask DisposeAsync() => await WorkFile.DeleteAsync(path, "media").ConfigureAwait(false);
}
