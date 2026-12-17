namespace Mulip.Application.Playback;

/// <summary>Kuyruğu Smart Mix sırasına dizen hizmet.</summary>
public interface IQueueMixer
{
    /// <param name="previous">Sıranın kendisinden sonra geleceği çalan şarkı.</param>
    /// <returns>Dizilmiş şarkılar; dışlanan türdekiler yer almaz.</returns>
    IReadOnlyList<Guid> Order(IReadOnlyList<Guid> songs, Guid? previous);
}
