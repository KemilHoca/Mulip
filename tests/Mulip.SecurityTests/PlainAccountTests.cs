using System.Text;
using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.PlainAccounts;
using Mulip.Infrastructure.Storage;
using Mulip.Tests.Shared;

namespace Mulip.SecurityTests;

/// <summary>Şifresiz hesaplar (Belge 01 §3.1, Aşama 13): gerçek klasörler üzerinde.</summary>
public sealed class PlainAccountTests : IDisposable
{
    private const string Password = "uygulama parolası";
    private const string Question = "İlk okulumun adı?";
    private const string Answer = "Işıklı Kent";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new();
    private readonly FakeSecureKeyStore _keys = new();
    private readonly FakeBootIdentity _boot = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Plain_account_keeps_songs_and_music_files_across_restarts()
    {
        var accounts = await StartAsync();
        Guid id;
        byte[] audio = [1, 2, 3, 4, 5];
        Guid media;
        await using (var account = await CreateAsync(accounts, PlainLock.None))
        {
            id = account.Id;
            Assert.False(account.IsEncrypted);
            Assert.False(account.IsDemo);
            Assert.NotNull(account.Media);
            media = await AddSongWithMusicAsync(account, "Benim Şarkım", audio);

            // Kullanıcının klasöre koyduğu dosya Mulip'in kapladığı alana sayılmaz.
            await File.WriteAllBytesAsync(Path.Combine(account.Folder, "notlarım.txt"), new byte[1000], Token);
            var before = await account.Inspector.MeasureAsync(Token);
            account.Artwork.Save(Guid.NewGuid(), new byte[300]);
            var usage = await account.Inspector.MeasureAsync(Token);
            Assert.Equal((5, 0, before.Images + 300), (usage.Songs, usage.Videos, usage.Images));
            Assert.Equal(before.Total + 300, usage.Total);
            Assert.True(usage.Other is > 0);
            var written = PlainAccountFiles.List(account.Folder).Own.Sum(path => new FileInfo(Path.Combine(account.Folder, path)).Length);
            Assert.Equal(written, usage.Total);
        }

        var entry = Assert.Single((await StartAsync()).Accounts);
        Assert.False(entry.IsEncrypted);
        var restarted = await StartAsync();
        await using var reopened = (await restarted.OpenPlainAsync(id, password: null)).Value!;
        using var library = await LibraryOf(reopened);
        Assert.Equal(["Benim Şarkım"], library.Current.Songs.Select(song => song.Title));
        Assert.Equal(audio, await File.ReadAllBytesAsync(reopened.Media!.PathOf(media), Token));
    }

    [Fact]
    public async Task Password_and_answer_are_never_written_in_plain_text()
    {
        var accounts = await StartAsync();
        await using var account = await CreateAsync(accounts, new PlainLock(Password, Question, Answer));
        var document = await File.ReadAllTextAsync(Path.Combine(account.Folder, "account.json"), Token);

        Assert.Contains(Question, JsonSerializer.Deserialize<JsonElement>(document).GetProperty("lock").GetProperty("question").GetString());
        foreach (var secret in new[] { Password, Answer, Answer.ToLowerInvariant(), "ışıklı kent" })
        {
            Assert.DoesNotContain(secret, document, StringComparison.Ordinal);
            Assert.DoesNotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes(secret)), document, StringComparison.Ordinal);
        }

        Assert.True(account.HasPassword);
        Assert.Equal(Question, account.SecurityQuestion);
        Assert.DoesNotContain(Password, new PlainLock(Password, Question, Answer).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Password_is_asked_on_every_open()
    {
        var accounts = await StartAsync();
        Guid id;
        await using (var account = await CreateAsync(accounts, new PlainLock(Password, Question, Answer)))
        {
            id = account.Id;
            Assert.False(account.RememberForNextStart());
        }

        var restarted = await StartAsync();
        Assert.Null(await restarted.TryResumeAsync(id));
        Assert.Equal(AccountError.WrongCredential, (await restarted.OpenPlainAsync(id, null)).Error);
        Assert.Equal(AccountError.WrongCredential, (await restarted.OpenPlainAsync(id, "yanlış parola 1")).Error);
        await using var opened = (await restarted.OpenPlainAsync(id, Password)).Value!;
        Assert.Equal("Ada", opened.Profile.Name);
    }

    /// <summary>"Beni hatırla" (1.1.2): parolalı şifresiz hesap da parolasız açılır; kilitleme ve yeni parola bunu bitirir.</summary>
    [Fact]
    public async Task Remembered_plain_account_opens_until_it_is_locked_or_its_password_changes()
    {
        var accounts = await StartAsync();
        Guid id;
        await using (var account = await CreateAsync(accounts, new PlainLock(Password, Question, Answer)))
        {
            id = account.Id;
            Assert.Null((await accounts.TryResumePlainAsync(id))?.Id);
            Assert.True(await accounts.SetPasswordRememberedAsync(account, remembers: true));
        }

        _boot.Current = "açılış-2";
        var restarted = await StartAsync();
        Assert.True(await restarted.OpensWithoutPasswordAsync(Assert.Single(restarted.Accounts)));
        await using (var resumed = await restarted.TryResumePlainAsync(id))
        {
            Assert.Equal("Ada", resumed!.Profile.Name);
        }

        Assert.True(await restarted.RequirePasswordAsync(id));
        Assert.Null(await restarted.TryResumePlainAsync(id));

        await using (var opened = (await restarted.OpenPlainAsync(id, Password)).Value!)
        {
            Assert.True(await restarted.SetPasswordRememberedAsync(opened, remembers: true));
        }

        Assert.Equal(AccountError.None, await restarted.ResetPlainPasswordAsync(id, Answer, "yeni parola 12"));
        Assert.False(await restarted.OpensWithoutPasswordAsync(Assert.Single(restarted.Accounts)));
        Assert.Null(await restarted.TryResumePlainAsync(id));
    }

    [Fact]
    public async Task Signed_out_plain_account_reopens_until_it_is_locked_or_the_app_closes()
    {
        var accounts = await StartAsync();
        var account = await CreateAsync(accounts, new PlainLock(Password, Question, Answer));
        var id = account.Id;
        await accounts.SignOutAsync(account);

        Assert.Null(await (await StartAsync()).TryResumePlainAsync(id));
        var resumed = await accounts.TryResumePlainAsync(id);
        Assert.Equal("Ada", resumed!.Profile.Name);
        Assert.False(await accounts.OpensWithoutPasswordAsync(Assert.Single(accounts.Accounts)));

        await accounts.SignOutAsync(resumed);
        Assert.True(await accounts.OpensWithoutPasswordAsync(Assert.Single(accounts.Accounts)));
        Assert.True(await accounts.RequirePasswordAsync(id));
        Assert.Null(await accounts.TryResumePlainAsync(id));
    }

    [Fact]
    public async Task Forgotten_password_is_reset_only_with_the_right_answer()
    {
        var accounts = await StartAsync();
        Guid id;
        await using (var account = await CreateAsync(accounts, new PlainLock(Password, Question, Answer)))
        {
            id = account.Id;
        }

        var card = (await accounts.ReadPlainAsync(id)).Card!;
        Assert.Equal((true, Question), (card.HasPassword, card.Question));
        Assert.Equal(AccountError.WrongAnswer, await accounts.ResetPlainPasswordAsync(id, "Başka Okul", "yeni parola 12"));
        Assert.Equal(AccountError.WrongCredential, (await accounts.OpenPlainAsync(id, "yeni parola 12")).Error);

        // Büyük-küçük harf ve baştaki, sondaki boşluklar önemli değildir; Türkçe "I" ve "ı" doğru eşleşir.
        Assert.Equal(AccountError.None, await accounts.ResetPlainPasswordAsync(id, "  IŞIKLI   KENT ", "yeni parola 12"));
        Assert.Equal(AccountError.WrongCredential, (await accounts.OpenPlainAsync(id, Password)).Error);
        await using (var opened = (await accounts.OpenPlainAsync(id, "yeni parola 12")).Value!)
        {
            Assert.Equal(Question, opened.SecurityQuestion);
        }

        Assert.Equal(AccountError.None, await accounts.ResetPlainPasswordAsync(id, Answer, newPassword: null));
        await using var free = (await accounts.OpenPlainAsync(id, null)).Value!;
        Assert.False(free.HasPassword);
        Assert.Null(free.SecurityQuestion);
    }

    [Fact]
    public async Task Password_can_be_set_changed_and_removed_in_settings()
    {
        var accounts = await StartAsync();
        await using var account = await CreateAsync(accounts, PlainLock.None);

        Assert.Equal(AccountError.QuestionRequired, await account.SetPasswordAsync(null, new PlainLock(Password, "", Answer)));
        Assert.Equal(AccountError.AnswerRequired, await account.SetPasswordAsync(null, new PlainLock(Password, Question, " ")));
        Assert.Equal(AccountError.None, await account.SetPasswordAsync(null, new PlainLock(Password, Question, Answer)));
        Assert.True(account.HasPassword);
        Assert.Equal(AccountError.None, await account.VerifyAsync(Password));

        Assert.Equal(AccountError.WrongCredential, await account.SetPasswordAsync("yanlış", new PlainLock("ikinci parola 1", "Soru?", "cevap")));
        Assert.Equal(AccountError.None, await account.SetPasswordAsync(Password, new PlainLock("ikinci parola 1", "Soru?", "cevap")));
        Assert.Equal(AccountError.WrongCredential, await account.VerifyAsync(Password));

        Assert.Equal(AccountError.WrongCredential, await account.RemovePasswordAsync(Password));
        Assert.Equal(AccountError.None, await account.RemovePasswordAsync("ikinci parola 1"));
        Assert.False(account.HasPassword);
        Assert.Equal(AccountError.None, await account.VerifyAsync(null));
    }

    [Fact]
    public async Task Same_account_is_not_opened_twice()
    {
        var accounts = await StartAsync();
        await using var account = await CreateAsync(accounts, PlainLock.None);

        Assert.Equal(AccountError.AlreadyOpen, (await (await StartAsync()).OpenPlainAsync(account.Id, null)).Error);
    }

    [Fact]
    public async Task Missing_folder_does_not_open_an_empty_library_and_stops_writes()
    {
        var accounts = await StartAsync();
        Guid id;
        string folder;
        await using (var account = await CreateAsync(accounts, PlainLock.None))
        {
            (id, folder) = (account.Id, account.Folder);
            using var library = await LibraryOf(account);
            await library.AddAsync("Bir");
            var lost = false;
            account.StorageLost += (_, _) => lost = true;

            // Harici disk çıkarıldı: yeni bir boş hesap yazılmaz (Belge 03 §18).
            File.Move(Path.Combine(folder, "account.json"), Path.Combine(_root, "kenarda.json"));
            await Assert.ThrowsAsync<IOException>(() => account.Preferences.SaveAsync(AppPreferences.Default));
            Assert.True(lost);
            Assert.Equal(LibraryLoadStatus.Unavailable, (await account.Library.LoadAsync(Token)).Status);
            Assert.False(File.Exists(Path.Combine(folder, "account.json")));
        }

        Directory.Move(folder, Path.Combine(_root, "taşındı"));
        Assert.Equal(AccountError.FolderMissing, (await accounts.OpenPlainAsync(id, null)).Error);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task Moving_copies_everything_and_leaves_foreign_files()
    {
        var accounts = await StartAsync();
        var account = await CreateAsync(accounts, PlainLock.None);
        var media = await AddSongWithMusicAsync(account, "Taşınan", [9, 8, 7]);
        var old = account.Folder;
        await File.WriteAllTextAsync(Path.Combine(old, "notlarım.txt"), "benim", Token);
        var disk = Directory.CreateDirectory(Path.Combine(_root, "disk")).FullName;

        var moved = await accounts.MoveAsync(account, disk, null, Token);

        Assert.Equal(AccountError.None, moved.Error);
        await using var session = (IPlainAccount)moved.Session;
        Assert.Equal(disk, Path.GetDirectoryName(session.Folder));
        Assert.Equal([Path.Combine(old, "notlarım.txt")], Directory.GetFileSystemEntries(old));
        Assert.Equal([9, 8, 7], await File.ReadAllBytesAsync(session.Media!.PathOf(media), Token));
        using var library = await LibraryOf(session);
        Assert.Equal(["Taşınan"], library.Current.Songs.Select(song => song.Title));
        Assert.Equal(session.Folder, Assert.Single((await StartAsync()).Accounts).Folder);
    }

    [Fact]
    public async Task Deleting_removes_only_mulip_files()
    {
        var accounts = await StartAsync();
        var account = await CreateAsync(accounts, PlainLock.None);
        await AddSongWithMusicAsync(account, "Silinen", [1]);
        var folder = account.Folder;
        Directory.CreateDirectory(Path.Combine(folder, "Music"));
        await File.WriteAllTextAsync(Path.Combine(folder, "Music", "benim.mp3"), "benim", Token);

        var (error, removal) = await accounts.DeleteAsync(account);

        Assert.Equal(AccountError.None, error);
        Assert.True(removal!.IsComplete);
        Assert.Equal([Path.Combine(folder, "Music", "benim.mp3")], Directory.GetFiles(folder, "*", SearchOption.AllDirectories));
        Assert.Empty((await StartAsync()).Accounts);
    }

    [Fact]
    public async Task Plain_and_encrypted_accounts_never_open_each_other()
    {
        var accounts = await StartAsync();
        string plainFolder;
        await using (var account = await CreateAsync(accounts, PlainLock.None))
        {
            plainFolder = account.Folder;
        }

        using var pending = (await accounts.PrepareAsync(new NewAccount("Gizli", "ana parola 12", "yedek parola 12", ""), null)).Value!;
        var encrypted = (await accounts.CreateAsync(pending)).Value!;
        var encryptedFolder = encrypted.Folder;
        await encrypted.DisposeAsync();

        var plain = new PlainAccounts(_keys, _clock);
        Assert.Equal(AccountError.NotAnAccount, (await plain.ReadCardAsync(encryptedFolder)).Error);
        Assert.Equal(AccountError.NotAnAccount, (await plain.OpenAsync(encrypted.Id, encryptedFolder, null)).Error);
        var demo = new MulipDataPaths(_root).Demo;
        Directory.CreateDirectory(demo.Directory);
        await File.WriteAllTextAsync(demo.LibraryFile, "{}", Token);
        Assert.Equal(AccountError.NotAnAccount, (await plain.OpenAsync(Guid.NewGuid(), demo.Directory, null)).Error);
        Assert.Equal("{}", await File.ReadAllTextAsync(demo.LibraryFile, Token));
        var vaults = new AccountVaults(_keys, _boot, _clock);
        Assert.NotEqual(AccountError.None, (await vaults.IdentifyAsync(plainFolder)).Error);

        // Listeye yeniden eklenen klasörün türü dosyalarından okunur.
        var fresh = new AccountService(new JsonAccountRegistry(new MulipDataPaths(Path.Combine(_root, "ikinci")), vaults), vaults, plain, _clock);
        await fresh.LoadAsync(Token);
        var (added, id) = await fresh.AddFolderAsync(plainFolder);
        Assert.Equal(AccountError.None, added);
        Assert.False(fresh.Accounts.Single(entry => entry.Id == id).IsEncrypted);
        Assert.Equal("Ada", fresh.Accounts.Single(entry => entry.Id == id).Name);
        Assert.Equal(AccountError.NotAnAccount, (await fresh.OpenAsync(id, new Credential(CredentialKind.Password, "ana parola 12"))).Error);
    }

    [Fact]
    public async Task Resume_ticket_opens_only_the_chosen_encrypted_account()
    {
        var accounts = await StartAsync();
        using var pending = (await accounts.PrepareAsync(new NewAccount("Gizli", "ana parola 12", "yedek parola 12", ""), null)).Value!;
        var encrypted = (await accounts.CreateAsync(pending)).Value!;
        Assert.True(encrypted.RememberForNextStart());
        await encrypted.DisposeAsync();
        await using (var plain = await CreateAsync(accounts, PlainLock.None))
        {
            // Şifresiz hesabı açmak belirteci harcar: bir sonraki açılışta şifreli hesap parola ister.
        }

        Assert.Null(await (await StartAsync()).TryResumeAsync(encrypted.Id));
    }

    [Fact]
    public void Old_registry_entries_are_read_as_encrypted()
    {
        var entry = JsonSerializer.Deserialize<AccountEntry>(
            """{"id":"0b4b3b9e-6d1c-4b7a-9c56-1f2e3d4c5b6a","name":"Eski","folder":"C:/x"}""", MulipJson.Options)!;

        Assert.True(entry.IsEncrypted);
    }

    [Fact]
    public async Task Half_created_folder_is_not_an_account_and_is_not_deleted_when_complete()
    {
        var folder = Path.Combine(_root, "yarım");
        Directory.CreateDirectory(Path.Combine(folder, "Music"));
        await File.WriteAllBytesAsync(Path.Combine(folder, "library.json"), [1, 2], Token);
        var plain = new PlainAccounts(_keys, _clock);

        Assert.Equal(AccountError.NotAnAccount, (await plain.ReadCardAsync(folder)).Error);

        var accounts = await StartAsync();
        await using var account = await CreateAsync(accounts, PlainLock.None);
        using (var library = await LibraryOf(account))
        {
            await library.AddAsync("Kalan");
        }

        // Taslak silme kaydı (kimliksiz) tamamlanmış hesaba hiç dokunmaz; kayıt yine de "bitti" sayılır.
        await plain.RemoveFolderAsync(Guid.Empty, account.Folder);
        await plain.RemoveFolderAsync(Guid.NewGuid(), account.Folder);

        Assert.True(File.Exists(Path.Combine(account.Folder, "account.json")));
        Assert.True(File.Exists(Path.Combine(account.Folder, "library.json")));
    }

    private async Task<AccountService> StartAsync()
    {
        var vaults = new AccountVaults(_keys, _boot, _clock);
        var accounts = new AccountService(new JsonAccountRegistry(new MulipDataPaths(_root), vaults), vaults, new PlainAccounts(_keys, _clock), _clock);
        await accounts.LoadAsync(Token);
        return accounts;
    }

    private static async Task<IPlainAccount> CreateAsync(AccountService accounts, PlainLock plainLock)
    {
        var created = await accounts.CreatePlainAsync(new NewPlainAccount("Ada", plainLock), null);
        Assert.Equal(AccountError.None, created.Error);
        return created.Value!;
    }

    private async Task<LibraryService> LibraryOf(IAccount account)
    {
        var library = new LibraryService(account.Library, _clock, account.Media, account.Artwork, retentionDays: null, account.Lyrics, account.Videos);
        Assert.Equal(LibraryState.Ready, (await library.LoadAsync(Token)).State);
        return library;
    }

    /// <summary>Şarkı ve onun müzik dosyası; dosyanın içeriği yalnız baytlarıyla denetlenir.</summary>
    internal static async Task<Guid> AddSongWithMusicAsync(IAccount account, string title, byte[] audio, TimeProvider? clock = null, string codec = "flac")
    {
        var library = new LibraryService(account.Library, clock ?? TimeProvider.System, account.Media, account.Artwork, retentionDays: null, account.Lyrics, account.Videos);
        using (library)
        {
            await library.LoadAsync(TestContext.Current.CancellationToken);
            var id = await library.AddAsync(title);
            var media = Guid.NewGuid();
            var info = new AudioInfo { Codec = codec, SampleRate = 44100, Channels = 2, SizeBytes = audio.Length };
            var work = account.Media!.CreateWorkFile(".flac");
            await File.WriteAllBytesAsync(work, audio, TestContext.Current.CancellationToken);
            account.Media!.Commit(work, media, ArchiveFormat.ExtensionOf(info));
            Assert.True((await library.ReplaceAllAsync(library.Current with
            {
                Media = [.. library.Current.Media, new MediaAsset
                {
                    Id = media, SongId = id, Source = info, Archive = info, Sha256 = "", IsBitExact = true, LastModifiedAt = DateTimeOffset.UtcNow,
                }],
            })).Succeeded);
            return media;
        }
    }
}
