using System.Security.Cryptography;
using System.Text;
using Mulip.Application.Accounts;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Lyrics;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Storage;
using Mulip.Tests.Shared;
using SkiaSharp;

namespace Mulip.SecurityTests;

/// <summary>Hesaba eklenen kapak ve fotoğrafların şifreli, hesaba bağlı ve artıksız saklandığını denetler.</summary>
public sealed class AccountArtworkTests : IDisposable
{
    private const string Password = "uzun ana parola 1";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new() { Now = DateTimeOffset.UtcNow };
    private readonly FakeSecureKeyStore _keys = new();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Images_and_profiles_are_unreadable_on_disk_and_survive_reopening()
    {
        var accounts = await StartAsync();
        Guid id;
        string folder;
        Guid imageId;
        await using (var session = await CreateAsync(accounts, "Ada"))
        {
            (id, folder) = (session.Id, accounts.Accounts[0].Folder);
            using var library = await LibraryOf(session);
            var artwork = new ArtworkService(session, new ArtworkProcessor());
            var artist = (await library.AddArtistAsync(new("GizliSanatci")
            {
                Biography = "GizliBiyografi", Notes = "GizliNot", CountryCode = "TR",
            })).Id!.Value;
            var result = await artwork.ApplyAsync(CreateImage(), image => library.AddArtistImageAsync(artist, image!.Value, asMain: true));
            Assert.True(result.Succeeded);
            await library.AddPlaylistAsync(new("GizliListe"));
            imageId = LibraryIndex.Of(library.Current).PhotoOf(library.Current.Artists.Single(item => item.Id == artist))!.Value;
            Assert.Null(session.Artwork.PublicPathOf(imageId));
            Assert.Empty(await session.Inspector.InspectAllAsync());
        }

        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
        Assert.Single(files, file => file.EndsWith($"{imageId:D}.jpg.enc", StringComparison.Ordinal));
        Assert.DoesNotContain(files, file => file.EndsWith(".tmp", StringComparison.Ordinal));
        foreach (var content in files.Select(File.ReadAllBytes))
        {
            foreach (var secret in new[] { "Gizli", "JFIF" })
            {
                Assert.Equal(-1, content.AsSpan().IndexOf(Encoding.UTF8.GetBytes(secret)));
            }
        }

        await using var reopened = (await accounts.OpenAsync(id, new(CredentialKind.Password, Password))).Value!;
        using var stream = reopened.Artwork.Open(imageId);
        using var bitmap = SKBitmap.Decode(stream);
        Assert.Equal(64, bitmap.Width);
    }

    [Fact]
    public async Task Damaged_swapped_or_foreign_images_are_rejected_and_reported()
    {
        var accounts = await StartAsync();
        await using var first = await CreateAsync(accounts, "Ada");
        await using var second = await CreateAsync(accounts, "Deniz");
        var image = RandomNumberGenerator.GetBytes(5000);
        using var library = await LibraryOf(first);
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        foreach (var id in ids)
        {
            first.Artwork.Save(id, image);
            Assert.True((await library.AddAlbumAsync(new($"Albüm {id}") { Artwork = new(id) })).Succeeded);
        }

        string PathOf(int account, Guid id) =>
            Path.Combine(accounts.Accounts[account].Folder, EncryptedFileStore.ArtworkDirectory, $"{id:D}.jpg.enc");
        var ada = accounts.Accounts.ToList().FindIndex(account => account.Id == first.Id);

        // Her bayt korunur.
        var original = File.ReadAllBytes(PathOf(ada, ids[0]));
        for (var index = 0; index < original.Length; index += 37)
        {
            var damaged = original.ToArray();
            damaged[index] ^= 1;
            File.WriteAllBytes(PathOf(ada, ids[0]), damaged);
            Assert.Throws<InvalidDataException>(() => first.Artwork.Open(ids[0]));
        }

        // Bir görsel diğerinin yerine geçemez.
        File.Copy(PathOf(ada, ids[1]), PathOf(ada, ids[0]), overwrite: true);
        Assert.Throws<InvalidDataException>(() => first.Artwork.Open(ids[0]));

        // Başka hesabın görseli açılmaz.
        second.Artwork.Save(ids[1], image);
        File.Copy(PathOf(1 - ada, ids[1]), PathOf(ada, ids[1]), overwrite: true);
        Assert.Throws<InvalidDataException>(() => first.Artwork.Open(ids[1]));

        File.Delete(PathOf(ada, ids[2]));
        first.Artwork.Save(Guid.NewGuid(), image);
        var findings = await first.Inspector.InspectAllAsync();
        Assert.Equal(3, findings.Count(finding => finding.Problem == IntegrityProblem.MissingArtwork));
        Assert.Single(findings, finding => finding.Problem == IntegrityProblem.OrphanedMedia);
        Assert.Equal(4, findings.Count);
    }

    [Fact]
    public async Task Locked_account_gives_no_image_and_deleted_images_leave_no_file()
    {
        var accounts = await StartAsync();
        var session = await CreateAsync(accounts, "Ada");
        var library = await LibraryOf(session);
        var artwork = new ArtworkService(session, new ArtworkProcessor());

        // Kaydedilemeyen işlem ve görsel olmayan dosya artık bırakmaz.
        Assert.Equal(LibraryError.NameRequired,
            (await artwork.ApplyAsync(CreateImage(), image => library.AddAlbumAsync(new("") { Artwork = new(image) }))).Error);
        var text = Path.Combine(_root, "metin.jpg");
        await File.WriteAllTextAsync(text, "görsel değil");
        Assert.Equal(LibraryError.InvalidImage,
            (await artwork.ApplyAsync(text, image => library.AddAlbumAsync(new("X") { Artwork = new(image) }))).Error);
        Assert.Empty(session.Artwork.List());

        var album = (await artwork.ApplyAsync(CreateImage(), image => library.AddAlbumAsync(new("Albüm") { Artwork = new(image) }))).Id!.Value;
        var first = library.Current.Albums[0].ArtworkId!.Value;
        await library.MoveToTrashAsync(LibraryEntity.Album, [album]);
        await library.EmptyTrashAsync();
        Assert.Empty(session.Artwork.List());

        // Geri alınan ekleme, yineleme için bekletilir; alan kapanınca artık kalmaz.
        await artwork.ApplyAsync(CreateImage(), image => library.AddAlbumAsync(new("Albüm") { Artwork = new(image) }));
        await library.UndoAsync();
        var kept = Assert.Single(session.Artwork.List());
        await library.RedoAsync();
        using (session.Artwork.Open(kept))
        {
        }

        await library.UndoAsync();
        library.Dispose();
        Assert.Empty(session.Artwork.List());

        session.Artwork.Save(first, new byte[100]);
        await accounts.LockAsync(session);
        Assert.Throws<IOException>(() => session.Artwork.Open(first));
        Assert.Throws<IOException>(() => session.Artwork.Save(first, new byte[100]));
    }

    [Fact]
    public async Task Lyrics_are_encrypted_bound_to_the_account_and_video_is_not_possible()
    {
        var accounts = await StartAsync();
        var session = await CreateAsync(accounts, "Ada");
        await using var other = await CreateAsync(accounts, "Deniz");
        var folder = accounts.Accounts.Single(account => account.Id == session.Id).Folder;
        var library = await LibraryOf(session);
        var lyrics = new LyricsService(session, library, new MediaReader(new FfmpegRunner(new FfmpegLocation(null))));
        var song = await library.AddAsync("Şarkı");
        var text = LrcFormat.Parse("[00:01.00]GizliSatır");
        Assert.True((await lyrics.SaveAsync(song, null, new("GizliSürüm", "GizliDil", "GizliAçıklama", text))).Succeeded);
        var version = Assert.Single(library.Current.Lyrics);
        Assert.Equal(text, await lyrics.ReadAsync(version));
        Assert.Null(session.Videos);
        Assert.Empty(await session.Inspector.InspectAllAsync());

        var path = Path.Combine(folder, EncryptedFileStore.LyricsDirectory, $"{version.TextId:D}.json.enc");
        Assert.All(Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(file => Path.GetExtension(file) != ".lock"),
            file => Assert.Equal(-1, ReadShared(file).AsSpan().IndexOf("Gizli"u8)));

        // Görsel dosyası söz yerine, başka hesabın sözü bu hesapta geçmez; bozuk dosya boş söz gibi gösterilmez.
        var original = File.ReadAllBytes(path);
        session.Artwork.Save(version.TextId, "[]"u8.ToArray());
        File.Copy(Path.Combine(folder, EncryptedFileStore.ArtworkDirectory, $"{version.TextId:D}.jpg.enc"), path, overwrite: true);
        Assert.Null(await lyrics.ReadAsync(version));
        session.Artwork.Delete(version.TextId);
        LyricsService.Write(other.Lyrics, version.TextId, text);
        var foreign = accounts.Accounts.Single(account => account.Id == other.Id).Folder;
        File.Copy(Path.Combine(foreign, EncryptedFileStore.LyricsDirectory, Path.GetFileName(path)), path, overwrite: true);
        Assert.Null(await lyrics.ReadAsync(version));
        Assert.Equal(IntegrityProblem.MissingLyrics, Assert.Single(await session.Inspector.InspectAllAsync()).Problem);

        File.WriteAllBytes(path, original);
        Assert.Equal(text, await lyrics.ReadAsync(version));
        await accounts.LockAsync(session);
        Assert.Null(await lyrics.ReadAsync(version));
    }

    private static byte[] ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var content = new MemoryStream();
        stream.CopyTo(content);
        return content.ToArray();
    }

    private string CreateImage()
    {
        var path = Path.Combine(_root, $"{Guid.NewGuid():N}.png");
        using var bitmap = new SKBitmap(64, 64);
        bitmap.Erase(SKColors.Teal);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private async Task<AccountService> StartAsync()
    {
        var paths = new MulipDataPaths(Path.Combine(_root, "veri"));
        var vaults = new AccountVaults(_keys, new FakeBootIdentity(), _clock);
        var accounts = new AccountService(new JsonAccountRegistry(paths, vaults), vaults, _clock);
        await accounts.LoadAsync();
        return accounts;
    }

    private static async Task<IAccountSession> CreateAsync(AccountService accounts, string name)
    {
        using var pending = (await accounts.PrepareAsync(new(name, Password, "uzun yedek parola 2", ""), null)).Value!;
        return (await accounts.CreateAsync(pending)).Value!;
    }

    private async Task<LibraryService> LibraryOf(IAccountSession session)
    {
        var library = new LibraryService(
            session.Library, _clock, session.Media, session.Artwork, retentionDays: null, session.Lyrics, session.Videos);
        Assert.Equal(LibraryState.Ready, (await library.LoadAsync()).State);
        return library;
    }
}
