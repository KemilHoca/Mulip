using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Backup;

internal sealed class BackupException(Mulip.Application.Backup.BackupError error, Exception? inner = null) : Exception(error.ToString(), inner)
{
    public Mulip.Application.Backup.BackupError Error => error;
}

/// <summary>
/// <c>.mylibrary</c> biçimi: sıkıştırmasız ZIP. İçinde hesabın zaten şifreli dosyaları durur; ayrıntılar
/// <c>docs/security/Yedek_Bicimi.md</c> belgesindedir.
/// </summary>
internal static class BackupFormat
{
    public const string Name = "mulip-backup";

    /// <summary>Yalnız belge, görsel ve söz içeren yedek. Mulip 1.0 da açar.</summary>
    public const int BasicVersion = 1;

    /// <summary>Müzik, video veya Canvas da içeren yedek.</summary>
    public const int MediaVersion = 2;

    /// <summary>İlk parça: şifresiz tanıtım ve yedekleme parolası zarfı.</summary>
    public const string HeaderEntry = "mulip-backup.json";

    /// <summary>Son parça: içeriğin şifreli listesi.</summary>
    public const string ManifestEntry = "manifest.enc";

    public const string ManifestType = "backup-manifest";
    public const int MaxHeaderSize = 64 * 1024;
    public const int MaxManifestSize = 512 * 1024 * 1024;

    /// <summary>Dosyanın gerçek adı yalnız şifreli listededir.</summary>
    public static string FileEntry(int index) => $"files/{index:D6}";
}

/// <summary>Yedeğin parola girilmeden okunabilen bölümü. Sır içermez.</summary>
internal sealed record BackupHeader
{
    public required string Format { get; init; }

    public required int FormatVersion { get; init; }

    public required Guid AccountId { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Yedekleme parolasıyla korunan ana anahtar; hesabın o günkü zarfının kopyasıdır.</summary>
    public required KeyEnvelope BackupPassword { get; init; }
}

internal enum BackupFileKind
{
    Document,
    Artwork,
    Lyrics,
    Music,
    Video,
    Canvas,
}

/// <param name="Name">Belgenin adı; müzik, video ve Canvas'ta dosyanın uzantısı; görsel ve sözde boş.</param>
/// <param name="Id">Şifreli dosyanın kimliği.</param>
internal sealed record BackupFile(BackupFileKind Kind, string Name, Guid Id, long Size, string Sha256);

internal sealed record BackupManifest(Guid AccountId, DateTimeOffset CreatedAt, string AccountName, IReadOnlyList<BackupFile> Files);
