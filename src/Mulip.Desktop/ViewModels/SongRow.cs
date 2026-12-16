namespace Mulip.Desktop.ViewModels;

/// <summary>Ekranda gösterilen şarkı. Satırı tanımlayan, adı değil <see cref="Id"/> değeridir.</summary>
public sealed record SongRow(Guid Id, string Title, string Artist, string Duration)
{
    public required string AddedAt { get; init; }

    public required string ModifiedAt { get; init; }

    public string? ArtworkPath { get; init; }

    /// <summary>Albüm, yayın tarihi ve türler; hiçbiri yoksa boştur.</summary>
    public string Profile { get; init; } = "";

    /// <summary>Kaynak ve arşiv dosyasının teknik bilgisi; müzik dosyası yoksa bunu söyler.</summary>
    public string Technical { get; init; } = "";

    /// <summary>Müzik dosyası var mı? Yoksa satır soluk görünür ve çalınamaz.</summary>
    public bool CanPlay { get; init; }

    /// <summary>Soluk satırın nedeni.</summary>
    public string? Hint => CanPlay ? null : Technical;
}
