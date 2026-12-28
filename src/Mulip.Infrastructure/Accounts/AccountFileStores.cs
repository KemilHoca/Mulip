using Mulip.Core.Library;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>Hesabın belge olmayan şifreli bir dosyası.</summary>
internal readonly record struct AccountFile(BackupFileKind Kind, Guid Id)
{
    public bool IsMedia => Kind is BackupFileKind.Music or BackupFileKind.Video or BackupFileKind.Canvas;
}

/// <summary>
/// Bir hesap klasörünün bütün şifreli dosyaları: görsel, söz, müzik, video ve Canvas. Yedekleme, birleştirme, yenileme ve kontrol
/// hepsini aynı yoldan işler; böylece yeni bir dosya türü birinde unutulmaz.
/// </summary>
/// <param name="folder">Hesabın veya birleştirme hazırlığının klasörü.</param>
internal sealed class AccountFileStores(string folder, Guid accountId, MasterKey key)
{
    public EncryptedFileStore Artwork { get; } = EncryptedFileStore.ForArtwork(folder, accountId, key);

    public EncryptedFileStore Lyrics { get; } = EncryptedFileStore.ForLyrics(folder, accountId, key);

    public AccountMedia Media { get; } = new(folder, accountId, key);

    /// <summary>Kütüphanenin kullandığı dosyalar; Çöp Kutusu'ndakiler dahil.</summary>
    /// <param name="photo">Profil fotoğrafı; kütüphanede kaydı yoktur.</param>
    public static IReadOnlyList<AccountFile> UsedBy(LibraryData library, Guid? photo) =>
    [
        .. library.AllFiles().Select(file => new AccountFile(KindOf(file.Kind), file.Id))
            .Concat(library.AllMedia().Select(media => new AccountFile(BackupFileKind.Music, media.Id)))
            .Concat(photo is { } id ? [new AccountFile(BackupFileKind.Artwork, id)] : Array.Empty<AccountFile>()).Distinct(),
    ];

    public IReadOnlyList<AccountFile> List() =>
    [
        .. Artwork.List().Select(id => new AccountFile(BackupFileKind.Artwork, id)),
        .. Lyrics.List().Select(id => new AccountFile(BackupFileKind.Lyrics, id)),
        .. ListMedia(),
    ];

    public IReadOnlyList<AccountFile> ListMedia() =>
        [.. new[] { BackupFileKind.Music, BackupFileKind.Video, BackupFileKind.Canvas }.SelectMany(kind => MediaOf(kind).List().Select(id => new AccountFile(kind, id)))];

    /// <returns>Diskteki şifreli boy; dosya yoksa 0.</returns>
    public long SizeOf(AccountFile file) => file.IsMedia ? MediaOf(file.Kind).SizeOf(file.Id) : SmallOf(file.Kind).SizeOf(file.Id);

    /// <returns>Müzik, video ve Canvas'ın uzantısı; ötekilerde boş.</returns>
    /// <exception cref="IOException">Dosya yok.</exception>
    public string ExtensionOf(AccountFile file) => file.IsMedia
        ? MediaOf(file.Kind).ExtensionOf(file.Id) ?? throw new FileNotFoundException("Medya dosyası bulunamadı.")
        : "";

    /// <summary>Çözülmüş içerik.</summary>
    /// <exception cref="InvalidDataException">Görsel veya söz bozuk.</exception>
    /// <exception cref="IOException">Dosya yok, medya bozuk veya hesap kilitli.</exception>
    public Stream Open(AccountFile file) => file.IsMedia ? MediaOf(file.Kind).Open(file.Id) : SmallOf(file.Kind).Open(file.Id);

    /// <summary>Dosyayı baştan sona doğrular ve diskteki şifreli hâlini açar.</summary>
    /// <exception cref="InvalidDataException">Dosya bozuk veya bu hesaba ait değil.</exception>
    /// <exception cref="IOException">Dosya yok veya okunamıyor.</exception>
    public Stream OpenEncrypted(AccountFile file, CancellationToken cancellationToken)
    {
        if (!file.IsMedia)
        {
            return new MemoryStream(SmallOf(file.Kind).ReadEncrypted(file.Id), writable: false);
        }

        MediaOf(file.Kind).Verify(file.Id, cancellationToken);
        return MediaOf(file.Kind).OpenEncrypted(file.Id);
    }

    /// <summary>İçeriği bu hesabın anahtarıyla şifreler ve diskten geri okuyup doğrular.</summary>
    /// <param name="extension">Medyanın uzantısı; ötekilerde kullanılmaz.</param>
    /// <param name="open">Çözülmüş kaynağı açar.</param>
    public void Save(AccountFile file, string extension, Func<Stream> open, CancellationToken cancellationToken)
    {
        if (file.IsMedia)
        {
            MediaOf(file.Kind).Save(file.Id, extension, open, cancellationToken);
            return;
        }

        var (content, store) = (ReadAll(open()), SmallOf(file.Kind));
        store.Save(file.Id, content);
        if (!ReadAll(store.Open(file.Id)).AsSpan().SequenceEqual(content))
        {
            throw new IOException("Şifrelenen dosya doğrulanamadı.");
        }
    }

    /// <summary>Aynı hesabın hazırlık klasöründe doğrulanmış dosyasını bu klasöre alır.</summary>
    public void TakeFrom(AccountFileStores staging, AccountFile file)
    {
        if (file.IsMedia)
        {
            MediaOf(file.Kind).TakeFrom(staging.MediaOf(file.Kind), file.Id);
        }
        else
        {
            SmallOf(file.Kind).TakeFrom(staging.SmallOf(file.Kind), file.Id);
        }
    }

    public bool Delete(AccountFile file) => file.IsMedia ? MediaOf(file.Kind).Delete(file.Id) : SmallOf(file.Kind).Delete(file.Id);

    /// <summary>Anahtar silinmeden önce çağrılır.</summary>
    public void Close()
    {
        Artwork.Close();
        Lyrics.Close();
        Media.Close();
    }

    public EncryptedMediaFolder MediaOf(BackupFileKind kind) => kind switch
    {
        BackupFileKind.Music => Media.Music,
        BackupFileKind.Video => Media.Videos,
        BackupFileKind.Canvas => Media.Canvases,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private EncryptedFileStore SmallOf(BackupFileKind kind) => kind switch
    {
        BackupFileKind.Artwork => Artwork,
        BackupFileKind.Lyrics => Lyrics,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static BackupFileKind KindOf(ManagedFileKind kind) => kind switch
    {
        ManagedFileKind.Artwork => BackupFileKind.Artwork,
        ManagedFileKind.Lyrics => BackupFileKind.Lyrics,
        ManagedFileKind.Video => BackupFileKind.Video,
        ManagedFileKind.Canvas => BackupFileKind.Canvas,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static byte[] ReadAll(Stream stream)
    {
        using (stream)
        {
            var content = new byte[stream.Length];
            stream.ReadExactly(content);
            return content;
        }
    }
}
