namespace Mulip.Application.Import;

/// <summary>
/// Okunacak bir ses veya video. Şifresiz dosyanın yolu vardır; şifreli dosyanın yoktur, içeriği yalnız bellekte çözülen bir akıştır.
/// </summary>
public sealed class MediaInput
{
    private readonly Func<Stream> _open;

    private MediaInput(string? path, string extension, Func<Stream> open) => (Path, Extension, _open) = (path, extension, open);

    /// <summary>Başka programın doğrudan açabileceği dosya; şifreli içerikte <c>null</c>.</summary>
    public string? Path { get; }

    /// <summary>İçeriğin biçimi, noktayla birlikte (ör. <c>.flac</c>).</summary>
    public string Extension { get; }

    /// <exception cref="IOException">Dosya yok veya okunamıyor.</exception>
    public long Length
    {
        get
        {
            if (Path is not null)
            {
                return new FileInfo(Path).Length;
            }

            using var stream = Open();
            return stream.Length;
        }
    }

    public static MediaInput File(string path) => new(
        path, System.IO.Path.GetExtension(path),

        // Paylaşım izni sayesinde okunan dosya da kalıcı olarak silinebilir.
        () => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024));

    /// <param name="open">Her çağrıda ileri sarılabilir yeni bir akış verir.</param>
    public static MediaInput Decrypted(string extension, Func<Stream> open) => new(null, extension, open);

    /// <summary>İleri sarılabilir yeni bir akış; çağıran kapatır.</summary>
    /// <exception cref="IOException">Dosya yok, okunamıyor, bozuk veya hesap kilitli.</exception>
    public Stream Open() => _open();
}

/// <summary>
/// Dönüştürülürken yazılan geçici içerik. Demo'da ve şifresiz hesapta düz dosyadır; şifreli hesapta anahtarı yalnız bellekte duran
/// şifreli dosyadır. Kapatılınca silinir.
/// </summary>
public interface IMediaWork : IAsyncDisposable
{
    /// <summary>Yazılan içerik. <see cref="MediaInput.Path"/> varsa dönüştürücü oraya doğrudan yazabilir.</summary>
    MediaInput Content { get; }

    /// <summary>Akışın tamamını yazar; önceki içerik gider.</summary>
    /// <exception cref="IOException">Yazılamadı.</exception>
    void Write(Stream source);

    /// <summary>Yazılmış içeriğin küçük bir bölümünü değiştirir (ör. sonradan belli olan süre).</summary>
    void Patch(long offset, byte[] bytes);
}
