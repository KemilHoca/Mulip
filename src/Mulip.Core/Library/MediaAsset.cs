namespace Mulip.Core.Library;

/// <summary>Bir ses dosyasının salt okunur teknik bilgisi.</summary>
public sealed record AudioInfo
{
    public required string Codec { get; init; }

    public required int SampleRate { get; init; }

    public required int Channels { get; init; }

    /// <summary>Kayıplı biçimlerde (ör. MP3) bit derinliği yoktur.</summary>
    public int? BitDepth { get; init; }

    public int? BitRateKbps { get; init; }

    public required long SizeBytes { get; init; }
}

/// <summary>Şarkının Mulip'in yönettiği FLAC kopyası. Dosya adı yalnız <see cref="Id"/> değeridir.</summary>
public sealed record MediaAsset
{
    public required Guid Id { get; init; }

    public required Guid SongId { get; init; }

    public required AudioInfo Source { get; init; }

    public required AudioInfo Archive { get; init; }

    public required string Sha256 { get; init; }

    /// <summary>Çözülen ses kaynakla bit bit aynıdır. Kayıplı veya 24 bitten derin kaynakta <c>false</c>.</summary>
    public required bool IsBitExact { get; init; }

    /// <summary>ReplayGain 2.0 düzeltmesi (dB). Analiz yapılamadıysa boştur; ses dosyası değişmez.</summary>
    public double? TrackGain { get; init; }

    public double? TrackPeak { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
