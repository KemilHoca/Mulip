namespace Mulip.Infrastructure.Accounts;

/// <summary>Bir belgenin geçerli şifreli dosyası. Dosyalar yerinde değiştirilmez; her kayıt yeni dosya üretir.</summary>
internal sealed record VaultFile
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required long Size { get; init; }

    /// <summary>Şifreli dosyanın ön kontrol özeti. Asıl doğrulama AES-GCM etiketidir.</summary>
    public required string Sha256 { get; init; }

    public required DateTimeOffset SavedAt { get; init; }

    /// <exception cref="InvalidDataException">Belgenin adı geçersiz.</exception>
    public string Path()
    {
        var file = VaultDocuments.FileNameOf(Name, Id);
        return System.IO.Path.Combine(VaultDocuments.DirectoryOf(Name), file);
    }

    /// <summary>Aynı baytların ikinci kopyası; tek dosya bozulursa içerik buradan onarılır.</summary>
    public string MirrorPath() => System.IO.Path.Combine(AccountVault.RecoveryDirectory, VaultDocuments.FileNameOf(Name, Id));
}

/// <summary>Hesabın hangi dosyalardan oluştuğunu söyleyen şifreli liste. Bir kayıt, manifest değişince geçerli olur.</summary>
internal sealed record VaultManifest
{
    public static VaultManifest Empty { get; } = new() { Revision = 0, SavedAt = DateTimeOffset.UnixEpoch, Files = [] };

    public int SchemaVersion { get; init; } = 1;

    public required long Revision { get; init; }

    public required DateTimeOffset SavedAt { get; init; }

    public required IReadOnlyList<VaultFile> Files { get; init; }

    public VaultFile? Find(string name) => Files.FirstOrDefault(file => file.Name == name);
}

/// <summary>Başlamış ama bitmemiş kaydın günlüğü. Yalnız dosya adları içerir; açılışta artıkları bulmaya yarar.</summary>
internal sealed record VaultJournal(IReadOnlyList<string> Created, IReadOnlyList<string> Obsolete);
