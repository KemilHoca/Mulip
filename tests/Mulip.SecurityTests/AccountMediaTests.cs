using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.PlainAccounts;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;
using Mulip.Tests.Shared;

namespace Mulip.SecurityTests;

/// <summary>Şifreli hesabın müzik, video ve Canvas dosyaları: saklama, kilit, bozulma ve hesap biçimi.</summary>
public sealed class AccountMediaTests : IDisposable
{
    private const string Password = "ana parola 1";
    private const string BackupPassword = "yedek parola 1";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new() { Now = DateTimeOffset.UtcNow };
    private readonly AccountService _accounts;
    private readonly AccountBackups _backups;

    public AccountMediaTests()
    {
        _accounts = Start("ilk");
        _backups = new AccountBackups(_clock);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Nothing_readable_is_written_while_adding_and_nothing_is_left_behind()
    {
        await using var session = await CreateAsync();
        var store = session.Media;
        var id = Guid.NewGuid();

        // Bir megabaytlık parçaların sınırlarını da kapsasın.
        var content = MediaSamples.Create("fLaC GizliMuzik", (2 << 20) + 123);
        Assert.Equal(0, content.AsSpan().LastIndexOf("fLaC"u8));
        await using (var work = store.CreateWork(".flac"))
        {
            work.Write(new MemoryStream(content));
            AssertNothingReadable(session.Folder, content);

            // Sonradan belli olan bölüm ilk iki parçanın sınırında da doğru yere gelir.
            var patch = Encoding.UTF8.GetBytes("GizliBaslik");
            foreach (var offset in new[] { 4, (1 << 20) - 45 })
            {
                work.Patch(offset, patch);
                patch.CopyTo(content, offset);
            }

            Assert.Equal(content, MediaSamples.Read(work.Content.Open()));
            store.Commit(work, id, ".flac");
        }

        AssertNothingReadable(session.Folder, content);
        Assert.Equal(content, MediaSamples.Read(store.OpenAudio(id)));
        Assert.Equal((null, ".flac", content.Length), (store.Find(id)!.Path, store.Find(id)!.Extension, store.Find(id)!.Length));
        Assert.Equal([$"{id:D}.flac.enc"], Directory.GetFiles(Path.Combine(session.Folder, "Music")).Select(Path.GetFileName));
        Assert.Empty(Directory.GetFiles(Path.Combine(session.Folder, "Operations", "work")));
        Assert.Equal([id], store.List());
        Assert.True(store.Delete(id));
        Assert.Null(store.Find(id));
        Assert.Throws<FileNotFoundException>(() => store.OpenAudio(id));
    }

    /// <summary>Çökmeden kalan geçici dosyanın anahtarı yoktur; açılışta silinir, süren işinkine dokunulmaz.</summary>
    [Fact]
    public async Task Leftover_work_files_are_removed_but_running_ones_stay()
    {
        await using var session = await CreateAsync();
        await using var running = session.Media.CreateWork(".flac");
        running.Write(new MemoryStream(MediaSamples.Music));
        var folder = Path.Combine(session.Folder, "Operations", "work");
        var leftover = Path.Combine(folder, $"{Guid.NewGuid():N}.enc");
        var foreign = Path.Combine(folder, "notlarım.enc");
        await File.WriteAllTextAsync(leftover, "artık", Token);
        await File.WriteAllTextAsync(foreign, "benim", Token);

        session.Media.ClearWorkFiles();
        session.Videos.ClearWorkFiles();

        Assert.False(File.Exists(leftover));
        Assert.True(File.Exists(foreign));
        Assert.Equal(MediaSamples.Music, MediaSamples.Read(running.Content.Open()));
    }

    /// <summary>Şifreli dosyalar yer değiştirince açılmaz: kimlik, tür, hesap ve klasör anahtarla birlikte doğrulanır.</summary>
    [Fact]
    public async Task Files_cannot_take_each_others_place()
    {
        await using var session = await CreateAsync();
        await using var other = await CreateAsync("Efe");
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await MediaSamples.CommitVideoAsync(session, ManagedFileKind.Video, first, MediaSamples.Video);
        await MediaSamples.CommitVideoAsync(session, ManagedFileKind.Canvas, second, MediaSamples.Canvas);
        await MediaSamples.CommitVideoAsync(other, ManagedFileKind.Video, second, MediaSamples.Video);
        var (video, canvas) = (PathOf(session, "Videos", first, ".mp4"), PathOf(session, "Canvas", second, ".mp4"));

        // Canvas, aynı kimlikle video klasörüne konur.
        File.Copy(canvas, PathOf(session, "Videos", second, ".mp4"));
        Assert.Throws<IOException>(() => session.Videos.Find(ManagedFileKind.Video, second)!.Open());

        // Video başka bir videonun adıyla konur.
        File.Copy(video, PathOf(session, "Videos", second, ".mp4"), overwrite: true);
        Assert.Throws<IOException>(() => session.Videos.Find(ManagedFileKind.Video, second)!.Open());

        // Başka hesabın dosyası konur.
        File.Copy(PathOf(other, "Videos", second, ".mp4"), PathOf(session, "Videos", second, ".mp4"), overwrite: true);
        Assert.Throws<IOException>(() => session.Videos.Find(ManagedFileKind.Video, second)!.Open());

        // Video, müzik klasörüne konur.
        Directory.CreateDirectory(Path.Combine(session.Folder, "Music"));
        File.Copy(video, PathOf(session, "Music", first, ".m4a"));
        Assert.Throws<IOException>(() => session.Media.OpenAudio(first));
    }

    [Fact]
    public async Task Damage_is_reported_as_an_error_and_never_returned_as_music()
    {
        await using var session = await CreateAsync();
        var id = Guid.NewGuid();
        var content = MediaSamples.Create("fLaC", (2 << 20) + 500);
        await MediaSamples.CommitMusicAsync(session, id, content);
        var path = PathOf(session, "Music", id, ".flac");
        var original = await File.ReadAllBytesAsync(path, Token);

        // Son parça açılışta, ortadaki parça oraya gelince anlaşılır.
        foreach (var length in new[] { 0, 10, 1 << 20, original.Length - 1 })
        {
            await File.WriteAllBytesAsync(path, original[..length], Token);
            Assert.Throws<IOException>(() => session.Media.OpenAudio(id));
        }

        var damaged = (byte[])original.Clone();
        damaged[(1 << 20) + 5000] ^= 1;
        await File.WriteAllBytesAsync(path, damaged, Token);
        await using var stream = session.Media.OpenAudio(id);
        var buffer = new byte[1 << 19];
        stream.ReadExactly(buffer);
        Assert.Equal(content[..buffer.Length], buffer);
        stream.Position = (1 << 20) + 5000;
        Array.Clear(buffer);
        Assert.Throws<IOException>(() => stream.Read(buffer));
        Assert.All(buffer, value => Assert.Equal(0, value));
    }

    [Fact]
    public async Task Closing_the_account_stops_every_open_stream_and_every_new_one()
    {
        var session = await CreateAsync();
        var id = Guid.NewGuid();
        await MediaSamples.CommitMusicAsync(session, id, MediaSamples.Create("fLaC", 3 << 20));
        var input = session.Media.Find(id)!;
        var stream = session.Media.OpenAudio(id);
        var work = session.Media.CreateWork(".flac");
        work.Write(new MemoryStream(MediaSamples.Music));

        // Oynatıcı sürekli okurken hesap kilitlenir.
        var reading = Task.Run(() =>
        {
            var buffer = new byte[4096];
            while (true)
            {
                stream.Position = 0;
                stream.ReadExactly(buffer);
            }
        }, Token);
        await Task.Delay(50, Token);
        await session.DisposeAsync();

        await Assert.ThrowsAsync<IOException>(() => reading);
        Assert.Throws<IOException>(() => input.Open());
        Assert.Throws<IOException>(() => session.Media.OpenAudio(id));
        Assert.Throws<IOException>(() => work.Content.Open());
        Assert.Throws<IOException>(() => work.Write(new MemoryStream(MediaSamples.Music)));
        Assert.Throws<IOException>(() => session.Media.Commit(work, Guid.NewGuid(), ".flac"));
        Assert.Throws<IOException>(() => session.Media.CreateWork(".flac"));
        await work.DisposeAsync();
        await stream.DisposeAsync();
        Assert.Empty(Directory.GetFiles(Path.Combine(session.Folder, "Operations", "work")));
        Assert.Single(Directory.GetFiles(Path.Combine(session.Folder, "Music")));
    }

    /// <summary>Yazma sürerken kilitlenen hesap işi bekler, yarım dosya bırakmaz.</summary>
    [Fact]
    public async Task Closing_during_a_write_leaves_no_partial_file()
    {
        var session = await CreateAsync();
        await MediaSamples.CommitMusicAsync(session, Guid.NewGuid(), MediaSamples.Music);
        using var started = new ManualResetEventSlim();
        var writing = Task.Run(() => session.Files.Media.Music.Save(Guid.NewGuid(), ".flac", () => new EndlessStream(started), Token), Token);
        started.Wait(Token);

        await session.DisposeAsync();

        await Assert.ThrowsAsync<IOException>(() => writing);
        Assert.Single(Directory.GetFiles(Path.Combine(session.Folder, "Music")));
    }

    /// <summary>Mulip 1.0 medyayı tanımaz ve sessizce yok sayardı; ilk dosyadan önce hesap onun açmayacağı biçime geçer.</summary>
    [Fact]
    public async Task Account_changes_to_the_new_format_only_when_media_is_added()
    {
        var session = await CreateAsync();
        Assert.Equal((1, 1), (VersionOf(session, "header"), VersionOf(session, "Recovery/header")));
        Assert.Equal(AccountError.None, await session.UpdateProfileAsync("Ada", "Müzik yok"));
        Assert.Equal(AccountError.None, await session.ChangePasswordAsync(CredentialKind.Password, new(CredentialKind.Password, Password), "yeni parola 2"));
        Assert.Equal(1, VersionOf(session, "header"));

        // Başlık yazılamazsa müzik de yazılmaz.
        var headers = new[] { "header", "Recovery/header" }.ToDictionary(name => Path.Combine(session.Folder, name), name => File.ReadAllBytes(Path.Combine(session.Folder, name)));
        headers.Keys.ToList().ForEach(File.Delete);
        await Assert.ThrowsAsync<IOException>(() => MediaSamples.CommitMusicAsync(session, Guid.NewGuid(), MediaSamples.Music));
        Assert.False(Directory.Exists(Path.Combine(session.Folder, "Music")));
        foreach (var (path, content) in headers)
        {
            await File.WriteAllBytesAsync(path, content, Token);
        }

        await MediaSamples.CommitMusicAsync(session, Guid.NewGuid(), MediaSamples.Music);
        Assert.Equal((2, 2), (VersionOf(session, "header"), VersionOf(session, "Recovery/header")));
        Assert.Equal(AccountError.None, await session.ChangePasswordAsync(CredentialKind.Password, new(CredentialKind.Password, "yeni parola 2"), Password));
        Assert.Equal(2, VersionOf(session, "header"));
        await session.DisposeAsync();

        foreach (var credential in new[] { new Credential(CredentialKind.Password, Password), new(CredentialKind.BackupPassword, BackupPassword) })
        {
            await using var opened = (await _accounts.OpenAsync(session.Id, credential)).Value!;
            Assert.True(((AccountSession)opened).Header.SupportsMedia);
        }

        // Sürüm imzalıdır: elle eskiye çevrilen başlık kabul edilmez.
        foreach (var path in headers.Keys)
        {
            var json = JsonNode.Parse(await File.ReadAllBytesAsync(path, Token))!;
            json["formatVersion"] = 1;
            await File.WriteAllTextAsync(path, json.ToJsonString(), Token);
        }

        Assert.NotEqual(AccountError.None, (await _accounts.OpenAsync(session.Id, new(CredentialKind.Password, Password))).Error);
    }

    [Fact]
    public async Task Unfinished_import_is_encrypted_and_stays_on_this_computer()
    {
        await using var session = await CreateAsync();
        var sessions = session.Media.Sessions;
        Assert.Null(await sessions.LoadAsync(Token));
        var item = new ImportItem
        {
            SongId = Guid.NewGuid(), MediaId = Guid.NewGuid(), ArtworkId = Guid.NewGuid(), SourcePath = @"C:\GizliKlasor\GizliSarki.mp3",
            SourceSize = 1, SourceModifiedUtc = _clock.Now.UtcDateTime, Fields = new ImportFields { Title = "GizliSarki" },
        };
        await sessions.SaveAsync(new ImportSession { Id = Guid.NewGuid(), StartedAt = _clock.Now, Items = [item] }, Token);

        Assert.Equal(item.SourcePath, Assert.Single((await sessions.LoadAsync(Token))!.Items).SourcePath);
        AssertNothingReadable(session.Folder, []);
        Assert.Contains(DocumentNames.ImportSession, DocumentNames.DeviceOnly);

        await sessions.DeleteAsync();
        Assert.Null(await sessions.LoadAsync(Token));
    }

    [Fact]
    public async Task Full_check_reports_missing_damaged_and_ownerless_files_and_deletes_nothing()
    {
        await using var session = await CreateWithMediaAsync();
        Assert.Empty(await session.InspectAllAsync(Token));
        var library = (await session.Library.LoadAsync(Token)).Data;
        var (music, video, canvas) = (library.Media[0].Id, library.Videos[0].Id, library.Canvases[0].Id);
        var ownerless = Guid.NewGuid();
        await MediaSamples.CommitMusicAsync(session, ownerless, MediaSamples.Music);
        File.Delete(PathOf(session, "Videos", video, ".mp4"));
        var damaged = await File.ReadAllBytesAsync(PathOf(session, "Music", music, ".flac"), Token);
        damaged[^20] ^= 1;
        await File.WriteAllBytesAsync(PathOf(session, "Music", music, ".flac"), damaged, Token);

        // Sağlam ama kayıttakinden başka içerik de sorundur.
        await MediaSamples.CommitVideoAsync(session, ManagedFileKind.Canvas, canvas, MediaSamples.Video);
        var before = Directory.GetFiles(session.Folder, "*", SearchOption.AllDirectories).Order().ToList();

        var findings = await session.InspectAllAsync(Token);

        Assert.Equal(
            new[]
            {
                (IntegrityProblem.MissingMedia, $"{music:D}"), (IntegrityProblem.MissingVideo, $"{video:D}"),
                (IntegrityProblem.MissingVideo, $"{canvas:D}"), (IntegrityProblem.OrphanedMedia, $"{ownerless:D}"),
            }.Order(),
            findings.Select(finding => (finding.Problem, finding.Subject)).Order());
        Assert.All(findings, finding => Assert.Equal(IntegrityAction.LeftUntouched, finding.Action));
        Assert.Equal(before, Directory.GetFiles(session.Folder, "*", SearchOption.AllDirectories).Order());

        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.InspectAllAsync(cancel.Token));
    }

    /// <summary>Müziksiz yedeği eski Mulip de açar; müzikli yedeği açmayıp daha yeni olduğunu söyler.</summary>
    [Fact]
    public async Task Backup_version_depends_on_its_content()
    {
        await using var empty = await CreateAsync();
        await using var full = await CreateWithMediaAsync();
        foreach (var (session, version) in new[] { (empty, 1), (full, 2) })
        {
            var path = await BackUpAsync(session);
            using var backup = (BackupReader)(await _backups.OpenAsync(path, BackupPassword, null, Token)).Value!;
            Assert.Equal(version, backup.Header.FormatVersion);
        }
    }

    [Fact]
    public async Task Damaged_or_missing_media_is_skipped_and_reported_by_the_backup()
    {
        await using var session = await CreateWithMediaAsync();
        var library = (await session.Library.LoadAsync(Token)).Data;
        var path = PathOf(session, "Music", library.Media[0].Id, ".flac");
        var content = await File.ReadAllBytesAsync(path, Token);
        content[2000] ^= 1;
        await File.WriteAllBytesAsync(path, content, Token);
        File.Delete(PathOf(session, "Videos", library.Videos[0].Id, ".mp4"));

        var target = Path.Combine(_root, "eksik.mylibrary");
        var result = await _backups.CreateAsync(session, target, BackupPassword, null, Token);

        Assert.Equal((BackupError.None, 2), (result.Error, result.Skipped));
        File.Delete(path);
        using var backup = (await _backups.OpenAsync(target, BackupPassword, null, Token)).Value!;
        var counts = (await _backups.PrepareMergeAsync(session, backup, Token)).Value!.Report.Counts;
        Assert.Equal((1, 1, 0), (Failed(MergeCategory.Music), Failed(MergeCategory.Videos), Failed(MergeCategory.Canvases)));

        int Failed(MergeCategory category) => counts.Single(count => count.Category == category).Failed;
    }

    /// <summary>Müziksiz hesap, müzikli yedekle birleşince önce yeni biçime geçer. Yenilenen hesap biçimini korur.</summary>
    [Fact]
    public async Task Merge_restore_and_renewal_keep_the_account_format_right()
    {
        await using var here = await CreateAsync();
        var there = await RestoreAsync(await BackUpAsync(here), Start("ikinci"));
        Assert.Equal(1, VersionOf(there, "header"));
        _clock.Now += TimeSpan.FromHours(1);
        await AddMediaAsync(there);
        var newer = await BackUpAsync(there);
        await there.DisposeAsync();

        using (var backup = (await _backups.OpenAsync(newer, BackupPassword, null, Token)).Value!)
        {
            var merge = (await _backups.PrepareMergeAsync(here, backup, Token)).Value!;
            Assert.Equal((1, true), (VersionOf(here, "header"), merge.ChangesAccountFormat));
            var version = 0;
            _backups.StepReached = step => version = step == "journal" ? VersionOf(here, "header") : version;
            Assert.Equal(BackupError.None, await _backups.ApplyMergeAsync(here, merge, null, Token));
            _backups.StepReached = null;
            Assert.Equal((2, 2), (version, VersionOf(here, "header")));
        }

        MediaSamples.AssertContent(here, (await here.Library.LoadAsync(Token)).Data);
        await using var restored = await RestoreAsync(newer, Start("üçüncü"));
        Assert.Equal(2, VersionOf(restored, "header"));
        MediaSamples.AssertContent(restored, (await restored.Library.LoadAsync(Token)).Data);

        using var pending = (await _accounts.PrepareRenewalAsync(here, Password, BackupPassword)).Value!;
        var renewed = (AccountSession)(await _accounts.RenewKeyAsync(here, pending, null, Token)).Session;
        Assert.Equal(2, VersionOf(renewed, "header"));
        MediaSamples.AssertContent(renewed, (await renewed.Library.LoadAsync(Token)).Data);
        await renewed.DisposeAsync();
    }

    /// <summary>Hesabın diski yedek sürerken çıkarsa kalan dosyalar "eksik" sayılıp yedek başarılı görünmez.</summary>
    [Fact]
    public async Task Backup_fails_when_the_account_disappears_while_it_is_written()
    {
        await using var session = await CreateWithMediaAsync();
        var documents = session.Vault.Files.Count(file => !DocumentNames.DeviceOnly.Contains(file.Name));
        var target = Path.Combine(_root, "yarim.mylibrary");
        var count = 0;
        _backups.StepReached = step =>
        {
            // Bütün belgeler ve ilk medya dosyası yazılırken.
            if (step == "file" && ++count == documents + 1)
            {
                File.Delete(Path.Combine(session.Folder, "header"));
                File.Delete(Path.Combine(session.Folder, "Recovery", "header"));
                foreach (var folder in new[] { "Music", "Videos", "Canvas" })
                {
                    Directory.Move(Path.Combine(session.Folder, folder), Path.Combine(_root, folder));
                }
            }
        };

        var result = await _backups.CreateAsync(session, target, BackupPassword, null, Token);

        Assert.True(count > documents);
        Assert.Equal(BackupError.StorageFailed, result.Error);
        Assert.Empty(Directory.GetFiles(_root));
    }

    /// <summary>Diskin okuyamadığı tek dosya yedeği ve denetimi durdurmaz; dosya ayrıca bildirilir.</summary>
    [Fact]
    public async Task One_unreadable_file_stops_neither_the_backup_nor_the_check()
    {
        await using var session = await CreateWithMediaAsync();
        var music = session.Media.List()[0];
        using (new FileStream(PathOf(session, "Music", music, ".flac"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var result = await _backups.CreateAsync(session, Path.Combine(_root, "a.mylibrary"), BackupPassword, null, Token);
            Assert.Equal((BackupError.None, 1), (result.Error, result.Skipped));
            Assert.Equal(
                (IntegrityProblem.MissingMedia, $"{music:D}"),
                Assert.Single(await session.InspectAllAsync(Token)) is var finding ? (finding.Problem, finding.Subject) : default);
        }

        Assert.Empty(await session.InspectAllAsync(Token));
    }

    [Theory]
    [InlineData("..\\..\\disari")]
    [InlineData("../../disari")]
    [InlineData("\\\\sunucu\\paylasim\\x")]
    [InlineData("C:\\x")]
    [InlineData("history-1")]
    [InlineData("history-2026-1/")]
    [InlineData("songs\n")]
    [InlineData("")]
    public async Task Backup_with_an_unsafe_document_name_is_refused(string name)
    {
        await using var session = await CreateAsync();
        var path = Path.Combine(_root, "kotu.mylibrary");
        await using (var stream = File.Create(path))
        {
            var created = _clock.GetUtcNow();
            using var writer = new BackupWriter(stream, new BackupHeader
            {
                Format = BackupFormat.Name, FormatVersion = 1, AccountId = session.Id, CreatedAt = created, BackupPassword = session.Header.BackupPassword,
            });
            await writer.AddAsync(
                BackupFileKind.Document, name, Guid.Empty, new MemoryStream(EncryptedBlob.Encrypt(session.Key, session.Id, name, Guid.NewGuid(), [1])), null, Token);
            writer.Finish(session.Key, session.Id, created, "Ada");
        }

        Assert.Equal(BackupError.Damaged, (await _backups.OpenAsync(path, BackupPassword, null, Token)).Error);
        await Assert.ThrowsAsync<InvalidDataException>(() => session.Vault.CommitAsync(new Dictionary<string, byte[]> { [name] = [1] }, cancellationToken: Token));
    }

    /// <summary>Sıkıştırılmış parça, küçük bir yedeğin belleği doldurmasına yol açabilirdi. Mulip böyle parça yazmaz.</summary>
    [Fact]
    public async Task Compressed_backup_parts_are_refused()
    {
        await using var session = await CreateWithMediaAsync();
        var path = await BackUpAsync(session);
        string[] names;
        using (var archive = ZipFile.OpenRead(path))
        {
            names = [.. archive.Entries.Select(entry => entry.FullName)];
        }

        foreach (var name in new[] { names[0], names[1], names[^1] })
        {
            var copy = Path.Combine(_root, $"{Guid.NewGuid():N}.mylibrary");
            using (var source = ZipFile.OpenRead(path))
            using (var target = ZipFile.Open(copy, ZipArchiveMode.Create))
            {
                foreach (var entry in source.Entries)
                {
                    await using var from = entry.Open();
                    await using var to = target.CreateEntry(
                        entry.FullName, entry.FullName == name ? CompressionLevel.SmallestSize : CompressionLevel.NoCompression).Open();
                    await from.CopyToAsync(to, Token);
                }
            }

            Assert.Equal(BackupError.Damaged, (await _backups.OpenAsync(copy, BackupPassword, null, Token)).Error);
        }
    }

    [Fact]
    public async Task Strange_merge_journal_does_not_block_the_account()
    {
        var session = await CreateWithMediaAsync();
        var folder = session.Folder;
        await session.DisposeAsync();
        await File.WriteAllTextAsync(
            Path.Combine(folder, "Operations", "merge.json"),
            $$"""{"staging":"merge-x","files":[{"kind":"document","id":"{{Guid.NewGuid()}}"},{"kind":"music","id":"{{Guid.NewGuid()}}"}] }""", Token);

        await using var reopened = (AccountSession)(await _accounts.OpenAsync(session.Id, new Credential(CredentialKind.Password, Password))).Value!;

        Assert.False(File.Exists(Path.Combine(folder, "Operations", "merge.json")));
        MediaSamples.AssertContent(reopened, (await reopened.Library.LoadAsync(Token)).Data);
    }

    /// <summary>Yedekten kurulum yarıda çökerse yarım klasör sonraki açılışta silinir.</summary>
    [Fact]
    public async Task Interrupted_restore_leaves_no_folder_behind()
    {
        string path;
        await using (var session = await CreateWithMediaAsync())
        {
            path = await BackUpAsync(session);
        }

        var accounts = Start("ikinci");
        var root = Path.Combine(_root, "ikinci");
        var hidden = Path.Combine(_root, "çökme");
        using var backup = (await _backups.OpenAsync(path, BackupPassword, null, Token)).Value!;
        using var pending = await _backups.PrepareRestoreAsync(backup, new RestoredAccount(true, "Yeni", Password, BackupPassword), accounts.NewFolder(null));
        await using var created = (await accounts.CreateAsync(pending, new Callback(_ =>
        {
            if (!Directory.Exists(hidden))
            {
                foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith(".lock", StringComparison.Ordinal)))
                {
                    var copy = Path.Combine(hidden, Path.GetRelativePath(root, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                    File.Copy(file, copy);
                }
            }
        }), Token)).Value!;

        // Kopya, çökme anındaki bilgisayardır; kayıt defterindeki yol da kopyayı gösterir.
        var registry = new MulipDataPaths(hidden).AccountRegistryFile;
        await File.WriteAllTextAsync(
            registry, (await File.ReadAllTextAsync(registry, Token)).Replace("ikinci", "çökme", StringComparison.Ordinal), Token);
        Assert.NotEmpty(Directory.GetDirectories(hidden, "*.creating-copy", SearchOption.AllDirectories));
        var restarted = Start("çökme");
        await restarted.LoadAsync(Token);
        Assert.Empty(Directory.GetDirectories(hidden, "*.creating-copy", SearchOption.AllDirectories));
        Assert.DoesNotContain("creating-copy", await File.ReadAllTextAsync(new MulipDataPaths(root).AccountRegistryFile, Token));
        Assert.True(Directory.Exists(created.Folder));
    }

    private sealed class Callback(Action<double> action) : IProgress<double>
    {
        public void Report(double value) => action(value);
    }

    [Fact]
    public async Task First_song_added_after_the_renewal_was_prepared_is_not_lost()
    {
        await using var session = await CreateAsync();
        using var pending = (await _accounts.PrepareRenewalAsync(session, Password, BackupPassword)).Value!;
        await AddMediaAsync(session);

        var change = await _accounts.RenewKeyAsync(session, pending, null, Token);

        Assert.Equal(AccountError.None, change.Error);
        await using var renewed = (AccountSession)change.Session;
        Assert.Equal(2, VersionOf(renewed, "header"));
        MediaSamples.AssertContent(renewed, (await renewed.Library.LoadAsync(Token)).Data);
    }

    [Fact]
    public async Task Damaged_music_stops_the_renewal_and_the_account_stays()
    {
        await using var session = await CreateWithMediaAsync();
        var path = PathOf(session, "Music", session.Media.List()[0], ".flac");
        var content = await File.ReadAllBytesAsync(path, Token);
        content[^30] ^= 1;
        await File.WriteAllBytesAsync(path, content, Token);
        using var pending = (await _accounts.PrepareRenewalAsync(session, Password, BackupPassword)).Value!;

        var change = await _accounts.RenewKeyAsync(session, pending, null, Token);

        Assert.Equal((AccountError.NeedsRepair, true), (change.Error, ReferenceEquals(session, change.Session)));
        Assert.Single(Directory.GetDirectories(Path.GetDirectoryName(session.Folder)!));
    }

    private AccountService Start(string computer)
    {
        var paths = new MulipDataPaths(Path.Combine(_root, computer));
        var vaults = new AccountVaults(new FakeSecureKeyStore(), new FakeBootIdentity(), _clock);
        return new AccountService(new JsonAccountRegistry(paths, vaults), vaults, new PlainAccounts(new FakeSecureKeyStore(), _clock), _clock);
    }

    private async Task<AccountSession> CreateAsync(string name = "Ada")
    {
        using var pending = (await _accounts.PrepareAsync(new NewAccount(name, Password, BackupPassword, ""), null)).Value!;
        return (AccountSession)(await _accounts.CreateAsync(pending, null, Token)).Value!;
    }

    private async Task<AccountSession> CreateWithMediaAsync()
    {
        var session = await CreateAsync("Dolu");
        await AddMediaAsync(session);
        return session;
    }

    private async Task AddMediaAsync(AccountSession session)
    {
        using var library = new LibraryService(session.Library, _clock, artwork: session.Artwork, lyrics: session.Lyrics);
        await library.LoadAsync(Token);
        var song = (await library.AddSongAsync(new SongDraft("GizliSarki", "GizliSanatci", "3:00"))).Id!.Value;
        await MediaSamples.AddAsync(session, library, song, _clock.Now);
    }

    private async Task<string> BackUpAsync(AccountSession session)
    {
        var path = Path.Combine(_root, $"{Guid.NewGuid():N}.mylibrary");
        Assert.Equal((BackupError.None, 0), await _backups.CreateAsync(session, path, BackupPassword, null, Token) is var result ? (result.Error, result.Skipped) : default);
        return path;
    }

    private async Task<AccountSession> RestoreAsync(string path, AccountService accounts)
    {
        using var backup = (await _backups.OpenAsync(path, BackupPassword, null, Token)).Value!;
        using var pending = await _backups.PrepareRestoreAsync(backup, new RestoredAccount(false, "", Password, ""), accounts.NewFolder(null));
        var created = await accounts.CreateAsync(pending, null, Token);
        Assert.Equal(AccountError.None, created.Error);
        return (AccountSession)created.Value!;
    }

    private static int VersionOf(AccountSession session, string header) =>
        (int)JsonNode.Parse(File.ReadAllBytes(Path.Combine(session.Folder, header)))!["formatVersion"]!;

    private static string PathOf(AccountSession session, string folder, Guid id, string extension) =>
        Path.Combine(session.Folder, folder, $"{id:D}{extension}.enc");

    /// <param name="plain">
    /// Dosyanın açık hâli. Her 64 KB'den 16 bayt aranır; "fLaC" gibi 4 baytlık bir dizi 2 MB şifreli veride ara sıra tesadüfen çıkar.
    /// </param>
    private static void AssertNothingReadable(string folder, byte[] plain)
    {
        foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(file => Path.GetFileName(file) != "session.lock"))
        {
            var content = File.ReadAllBytes(file).AsSpan();
            Assert.Equal(-1, content.IndexOf("Gizli"u8));
            for (var offset = 0; offset + 16 <= plain.Length; offset += 1 << 16)
            {
                Assert.Equal(-1, content.IndexOf(plain.AsSpan(offset, 16)));
            }
        }
    }

    /// <summary>Hesap kapanana kadar bitmeyen kaynak.</summary>
    private sealed class EndlessStream(ManualResetEventSlim started) : MemoryStream
    {
        public override int Read(Span<byte> buffer)
        {
            started.Set();
            Thread.Sleep(1);
            buffer.Clear();
            return buffer.Length;
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
    }
}
