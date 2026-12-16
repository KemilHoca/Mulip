using Mulip.Application.Import;

namespace Mulip.Desktop.Services;

/// <summary>Ekranda gösterilecek görsel. Demo'da düz dosyadan, hesapta şifresi çözülerek bellekten okunur.</summary>
public sealed record ArtworkSource(IArtworkStore Store, Guid Id)
{
    /// <summary>İşletim sisteminin medya kutusuna verilebilecek yol; hesap görsellerinde yoktur.</summary>
    public string? PublicPath => Store.PublicPathOf(Id);

    public static ArtworkSource? From(IArtworkStore store, Guid? id) => id is { } known ? new(store, known) : null;

    public Stream Open() => Store.Open(Id);
}
