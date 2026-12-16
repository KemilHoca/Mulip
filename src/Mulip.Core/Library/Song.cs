using System.Collections.ObjectModel;

namespace Mulip.Core.Library;

public sealed record Song
{
    /// <summary>Şarkının değişmeyen kimliği. Aynı adlı şarkılar yalnız bununla ayırt edilir.</summary>
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    public required SongDuration Duration { get; init; }

    /// <summary>Bilinmiyorsa boştur; bugünün tarihi atanmaz.</summary>
    public PartialDate? ReleaseDate { get; init; }

    public string Description { get; init; } = "";

    public string Notes { get; init; } = "";

    /// <summary>Şarkının kendi kapağı; boşsa varsayılan görsel gösterilir.</summary>
    public Guid? ArtworkId { get; init; }

    /// <summary>Mulip'te karşılığı olmayan kaynak etiketleri; gösterilmese de kaybolmaz.</summary>
    public IReadOnlyDictionary<string, string> AdditionalMetadata { get; init; } = ReadOnlyDictionary<string, string>.Empty;

    public required DateTimeOffset AddedAt { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
