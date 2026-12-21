namespace Mulip.Core.Playback;

public enum QueueSourceKind
{
    Library,
    Favorites,
    Artist,
    Album,
    Playlist,

    /// <summary>Ana ekran rafı; kimliği rafın adresidir.</summary>
    Shelf,
    Mix,
    Search,
    Statistics,
    History,
}

/// <summary>Kuyruğun kurulduğu yer: "nereden çalınıyor" bilgisi (özellik turu 2, 6. madde).</summary>
/// <param name="Id">Sanatçı, albüm, çalma listesi veya raf; diğerlerinde boştur.</param>
public sealed record QueueSource(QueueSourceKind Kind, Guid? Id = null);
