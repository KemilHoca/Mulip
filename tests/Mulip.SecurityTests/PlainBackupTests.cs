using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.PlainAccounts;
using Mulip.Infrastructure.PlainAccounts.Backup;
using Mulip.Infrastructure.Storage;
using Mulip.Tests.Shared;

namespace Mulip.SecurityTests;

/// <summary>Şifresiz hesabın <c>.mylibrary-open</c> yedeği, geri yükleme ve birleştirme (Belge 03 §13, Aşama 13).</summary>
public sealed class PlainBackupTests : IDisposable
{
    private const string Password = "uygulama parolası";
    private const string Answer = "gizli cevap";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new();
    private readonly PlainBackups _backups;

    public PlainBackupTests() => _backups = new PlainBackups(_clock);

    private string BackupPath => Path.Combine(_root, "Ada.mylibrary-open");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Hesabın diski yedek sürerken çıkarsa eksik yedek başarılı görünmez.</summary>
    [Fact]
    public async Task Backup_fails_when_the_account_disappears_while_it_is_written()
    {
        var computer = await Computer.StartAsync(_root, "bir", _clock);
        await using var account = await computer.CreateAsync(PlainLock.None);
        await PlainAccountTests.AddSongWithMusicAsync(account, "Yeni", [3, 3], _clock);
        var isGone = false;
        _backups.StepReached = step =>
        {
            if (step == "file" && !isGone)
            {
                isGone = true;
                foreach (var file in Directory.GetFiles(account.Folder, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith(".lock", StringComparison.Ordinal)))
                {
                    File.Delete(file);
                }
            }
        };

        var result = await _backups.CreateAsync(account, BackupPath, null, Token);

        Assert.True(isGone);
        Assert.Equal(BackupError.StorageFailed, result.Error);
        Assert.False(File.Exists(BackupPath));
    }

    [Fact]
    public async Task Backup_holds_music_but_not_the_password_or_device_files()
    {
        var computer = await Computer.StartAsync(_root, "bir", _clock);
        await using var account = await computer.CreateAsync(new PlainLock(Password, "Soru?", Answer));
        await PlainAccountTests.AddSongWithMusicAsync(account, "Yedekli", [4, 5, 6], _clock);
        await account.Documents.SaveAsync(DocumentNames.Window, new { Width = 1 }, Token);

        var result = await _backups.CreateAsync(account, BackupPath, null, Token);

        Assert.Equal((BackupError.None, 0), (result.Error, result.Skipped));
        Assert.Equal(new FileInfo(BackupPath).Length, result.Size);
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
        using var zip = ZipFile.OpenRead(BackupPath);
        var manifest = JsonNode.Parse(zip.GetEntry("manifest.json")!.Open())!;
        var names = manifest["files"]!.AsArray().Select(file => file!["path"]!.GetValue<string>()).ToList();
        Assert.Contains("account.json", names);
        Assert.Contains("library.json", names);
        Assert.Contains(names, name => name.StartsWith("Music/", StringComparison.Ordinal));
        Assert.DoesNotContain(names, name => name.Contains("window", StringComparison.Ordinal) || name.Contains("session.lock", StringComparison.Ordinal));
        var document = new StreamReader(zip.GetEntry($"files/{names.IndexOf("account.json"):D6}")!.Open()).ReadToEnd();
        Assert.Null(JsonNode.Parse(document)!["lock"]);

        using var opened = (await _backups.OpenAsync(BackupPath, null, Token)).Value!;
        Assert.Equal((account.Id, "Ada", false), (opened.AccountId, opened.AccountName, opened.IsEncrypted));
    }

    [Fact]
    public async Task One_changed_byte_is_reported_as_damage()
    {
        var computer = await Computer.StartAsync(_root, "bir", _clock);
        await using (var account = await computer.CreateAsync(PlainLock.None))
        {
            await PlainAccountTests.AddSongWithMusicAsync(account, "Bozulacak", Encoding.UTF8.GetBytes("müzik müzik müzik"), _clock);
            Assert.True((await _backups.CreateAsync(account, BackupPath, null, Token)).Succeeded);
        }

        var bytes = await File.ReadAllBytesAsync(BackupPath, Token);
        var index = bytes.AsSpan().IndexOf("müzik müzik"u8);
        bytes[index] ^= 1;
        await File.WriteAllBytesAsync(BackupPath, bytes, Token);

        Assert.Equal(BackupError.Damaged, (await _backups.OpenAsync(BackupPath, null, Token)).Error);
        await File.WriteAllTextAsync(BackupPath, "değil", Token);
        Assert.Equal(BackupError.NotABackup, (await _backups.OpenAsync(BackupPath, null, Token)).Error);
    }

    [Fact]
    public async Task Paths_outside_the_account_are_rejected()
    {
        var computer = await Computer.StartAsync(_root, "bir", _clock);
        await using (var account = await computer.CreateAsync(PlainLock.None))
        {
            Assert.True((await _backups.CreateAsync(account, BackupPath, null, Token)).Succeeded);
        }

        // Liste, kimsenin değiştiremeyeceği bir şey değildir: ad hesabın dışını gösterirse yedek reddedilir.
        Rewrite(manifest =>
        {
            var file = manifest["files"]!.AsArray()[1]!;
            file["path"] = "../../dışarı.json";
        });

        Assert.Equal(BackupError.Damaged, (await _backups.OpenAsync(BackupPath, null, Token)).Error);
        Assert.False(File.Exists(Path.Combine(_root, "dışarı.json")));
    }

    [Theory]
    [InlineData("flac", ".flac")]
    [InlineData("mp3", ".mp3")]
    [InlineData("aac", ".m4a")]
    public async Task Backup_is_restored_as_the_same_or_a_separate_account(string codec, string extension)
    {
        var first = await Computer.StartAsync(_root, "bir", _clock);
        Guid id;
        Guid media;
        await using (var account = await first.CreateAsync(PlainLock.None))
        {
            id = account.Id;
            media = await PlainAccountTests.AddSongWithMusicAsync(account, "Taşınacak", [7, 7, 7], _clock, codec);
            Assert.True((await _backups.CreateAsync(account, BackupPath, null, Token)).Succeeded);
        }

        var second = await Computer.StartAsync(_root, "iki", _clock);
        using (var backup = (IOpenedPlainBackup)(await _backups.OpenAsync(BackupPath, null, Token)).Value!)
        {
            var restored = await second.Accounts.RestorePlainAsync(null, folder =>
                _backups.RestoreAsync(backup, new PlainRestore(false, "Ada", new PlainLock(Password, "Soru?", Answer)), folder, null, Token));
            await using var same = restored.Value!;
            Assert.Equal(id, same.Id);
            Assert.True(same.HasPassword);
            Assert.Equal([7, 7, 7], await File.ReadAllBytesAsync(same.Media!.PathOf(media), Token));
            Assert.Equal($"{media:D}{extension}", Path.GetFileName(same.Media!.PathOf(media)));
            Assert.Equal(["Taşınacak"], (await same.Library.LoadAsync(Token)).Data.Songs.Select(song => song.Title));
        }

        using (var backup = (IOpenedPlainBackup)(await _backups.OpenAsync(BackupPath, null, Token)).Value!)
        {
            var restored = await second.Accounts.RestorePlainAsync(null, folder =>
                _backups.RestoreAsync(backup, new PlainRestore(true, "Ada'nın kopyası", PlainLock.None), folder, null, Token));
            await using var copy = restored.Value!;
            Assert.NotEqual(id, copy.Id);
            Assert.Equal("Ada'nın kopyası", copy.Profile.Name);
            Assert.False(copy.HasPassword);
        }

        var restarted = await Computer.StartAsync(_root, "iki", _clock);
        Assert.Equal(2, restarted.Accounts.Accounts.Count);
        Assert.All(restarted.Accounts.Accounts, entry => Assert.False(entry.IsEncrypted));
        Assert.Empty(Directory.GetDirectories(Path.Combine(_root, "iki"), "*.creating-copy", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Cancelled_restore_leaves_nothing_behind()
    {
        var first = await Computer.StartAsync(_root, "bir", _clock);
        await using (var account = await first.CreateAsync(PlainLock.None))
        {
            await PlainAccountTests.AddSongWithMusicAsync(account, "Bir", [1], _clock);
            Assert.True((await _backups.CreateAsync(account, BackupPath, null, Token)).Succeeded);
        }

        var second = await Computer.StartAsync(_root, "iki", _clock);
        using var cancellation = new CancellationTokenSource();
        _backups.StepReached = step =>
        {
            if (step == "ready")
            {
                cancellation.Cancel();
            }
        };
        using var backup = (IOpenedPlainBackup)(await _backups.OpenAsync(BackupPath, null, Token)).Value!;

        var restored = await second.Accounts.RestorePlainAsync(null, folder =>
            _backups.RestoreAsync(backup, new PlainRestore(true, "Kopya", PlainLock.None), folder, null, cancellation.Token));

        Assert.Equal(AccountError.Cancelled, restored.Error);
        Assert.Empty(second.Accounts.Accounts);
        var data = Path.Combine(_root, "iki");
        Assert.Empty(Directory.GetFiles(data, "account.json", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetDirectories(data, "*.creating-copy", SearchOption.AllDirectories));
    }

    /// <summary>MP3 saklamayı bilmeyen eski Mulip yedeği "yeni sürüm" diye reddeder; yeni Mulip eski yedeği açar.</summary>
    [Fact]
    public async Task Older_backup_version_still_opens()
    {
        var computer = await Computer.StartAsync(_root, "bir", _clock);
        await using (var account = await computer.CreateAsync(PlainLock.None))
        {
            await PlainAccountTests.AddSongWithMusicAsync(account, "Eski yedek", [3], _clock);
            Assert.True((await _backups.CreateAsync(account, BackupPath, null, Token)).Succeeded);
        }

        foreach (var (version, expected) in ((int, BackupError)[])[(1, BackupError.None), (3, BackupError.NewerVersion)])
        {
            using (var zip = ZipFile.Open(BackupPath, ZipArchiveMode.Update))
            {
                var entry = zip.GetEntry("mulip-open-backup.json")!;
                JsonNode header;
                using (var stream = entry.Open())
                {
                    header = JsonNode.Parse(stream)!;
                }

                Assert.Equal(version == 1 ? 2 : 1, (int)header["formatVersion"]!);
                header["formatVersion"] = version;
                entry.Delete();
                using var target = zip.CreateEntry("mulip-open-backup.json").Open();
                target.Write(Encoding.UTF8.GetBytes(header.ToJsonString()));
            }

            var opened = await _backups.OpenAsync(BackupPath, null, Token);
            Assert.Equal(expected, opened.Error);
            opened.Value?.Dispose();
        }
    }

    [Theory]
    [InlineData("flac")]
    [InlineData("mp3")]
    [InlineData("aac")]
    public async Task Merge_brings_new_songs_and_their_music(string codec)
    {
        var (first, second, id) = await TwoComputersAsync();
        Guid media;
        await using (var there = (await second.Accounts.OpenPlainAsync(id, null)).Value!)
        {
            media = await PlainAccountTests.AddSongWithMusicAsync(there, "İkinci bilgisayarda", [2, 2], _clock, codec);
            Assert.True((await _backups.CreateAsync(there, BackupPath, null, Token)).Succeeded);
        }

        await using var here = (await first.Accounts.OpenPlainAsync(id, null)).Value!;
        using var backup = (IOpenedPlainBackup)(await _backups.OpenAsync(BackupPath, null, Token)).Value!;
        var merge = (await _backups.PrepareMergeAsync(here, backup, Token)).Value!;
        Assert.True(merge.Report.Counts.Sum(count => count.Added) > 0);
        Assert.Equal(["Bir"], (await here.Library.LoadAsync(Token)).Data.Songs.Select(song => song.Title));

        Assert.Equal(BackupError.None, await _backups.ApplyMergeAsync(here, merge, null, Token));

        Assert.Equal(["Bir", "İkinci bilgisayarda"], (await here.Library.LoadAsync(Token)).Data.Songs.Select(song => song.Title).Order());
        Assert.Equal([2, 2], await File.ReadAllBytesAsync(here.Media!.PathOf(media), Token));
        Assert.Empty(Directory.GetDirectories(Path.Combine(here.Folder, "Operations"), "merge-*"));
        Assert.False(File.Exists(Path.Combine(here.Folder, "Operations", "merge.json")));
        Assert.Single(Directory.GetDirectories(Path.Combine(here.Folder, "Recovery"), "before-merge-*"));
    }

    [Fact]
    public async Task Merge_keeps_the_password_of_the_account()
    {
        var first = await Computer.StartAsync(_root, "bir", _clock);
        await using var account = await first.CreateAsync(new PlainLock(Password, "Soru?", Answer));
        Assert.True((await _backups.CreateAsync(account, BackupPath, null, Token)).Succeeded);
        using var backup = (IOpenedPlainBackup)(await _backups.OpenAsync(BackupPath, null, Token)).Value!;

        Assert.Equal(BackupError.None, await _backups.ApplyMergeAsync(account, (await _backups.PrepareMergeAsync(account, backup, Token)).Value!, null, Token));

        Assert.True(account.HasPassword);
        Assert.Equal(AccountError.None, await account.VerifyAsync(Password));
    }

    [Fact]
    public async Task Backup_of_another_account_is_not_merged()
    {
        var computer = await Computer.StartAsync(_root, "bir", _clock);
        await using var one = await computer.CreateAsync(PlainLock.None);
        await using var other = await computer.CreateAsync(PlainLock.None);
        Assert.True((await _backups.CreateAsync(other, BackupPath, null, Token)).Succeeded);
        using var backup = (IOpenedPlainBackup)(await _backups.OpenAsync(BackupPath, null, Token)).Value!;

        Assert.Equal(BackupError.DifferentAccount, (await _backups.PrepareMergeAsync(one, backup, Token)).Error);
        Assert.Equal(BackupError.InsideAccount, (await _backups.CreateAsync(one, Path.Combine(one.Folder, "Music", "x.mylibrary-open"), null, Token)).Error);
    }

    [Theory]
    [InlineData("staging", false)]
    [InlineData("snapshot", false)]
    [InlineData("journal", true)]
    [InlineData("file", true)]
    [InlineData("commit", true)]
    public async Task Interrupted_merge_leaves_either_the_old_or_the_new_account(string step, bool isApplied)
    {
        var (first, second, id) = await TwoComputersAsync();
        await using (var there = (await second.Accounts.OpenPlainAsync(id, null)).Value!)
        {
            await PlainAccountTests.AddSongWithMusicAsync(there, "Yeni", [3, 3], _clock);
            Assert.True((await _backups.CreateAsync(there, BackupPath, null, Token)).Succeeded);
        }

        string folder;
        await using (var here = (await first.Accounts.OpenPlainAsync(id, null)).Value!)
        {
            folder = here.Folder;
            using var backup = (IOpenedPlainBackup)(await _backups.OpenAsync(BackupPath, null, Token)).Value!;
            var merge = (await _backups.PrepareMergeAsync(here, backup, Token)).Value!;
            _backups.StepReached = reached =>
            {
                if (reached == step)
                {
                    throw new IOException("Elektrik kesildi.");
                }
            };

            Assert.Equal(BackupError.StorageFailed, await _backups.ApplyMergeAsync(here, merge, null, Token));
            _backups.StepReached = null;
        }

        // Yeniden açılış yarım işi tamamlar (günlük yazıldıysa) veya artıklarını siler.
        var restarted = await Computer.StartAsync(_root, "bir", _clock);
        await using var reopened = (await restarted.Accounts.OpenPlainAsync(id, null)).Value!;
        var titles = (await reopened.Library.LoadAsync(Token)).Data.Songs.Select(song => song.Title).Order().ToList();
        Assert.Equal(isApplied ? ["Bir", "Yeni"] : ["Bir"], titles);
        Assert.Empty(Directory.GetDirectories(Path.Combine(folder, "Operations"), "merge-*"));
        Assert.False(File.Exists(Path.Combine(folder, "Operations", "merge.json")));
        var library = (await reopened.Library.LoadAsync(Token)).Data;
        Assert.All(library.Media, asset => Assert.True(File.Exists(reopened.Media!.PathOf(asset.Id))));
    }

    /// <summary>"Bir" şarkılı hesap birinci bilgisayarda; aynı hesap yedekten ikinci bilgisayara kurulmuş.</summary>
    private async Task<(Computer First, Computer Second, Guid Id)> TwoComputersAsync()
    {
        var first = await Computer.StartAsync(_root, "bir", _clock);
        Guid id;
        var path = Path.Combine(_root, "ilk.mylibrary-open");
        await using (var account = await first.CreateAsync(PlainLock.None))
        {
            id = account.Id;
            await PlainAccountTests.AddSongWithMusicAsync(account, "Bir", [1, 1], _clock);
            Assert.True((await _backups.CreateAsync(account, path, null, Token)).Succeeded);
        }

        var second = await Computer.StartAsync(_root, "iki", _clock);
        using (var backup = (IOpenedPlainBackup)(await _backups.OpenAsync(path, null, Token)).Value!)
        {
            var restored = await second.Accounts.RestorePlainAsync(null, folder =>
                _backups.RestoreAsync(backup, new PlainRestore(false, "Ada", PlainLock.None), folder, null, Token));
            await restored.Value!.DisposeAsync();
        }

        _clock.Now += TimeSpan.FromHours(1);
        return (first, second, id);
    }

    /// <summary>Yedeğin listesini değiştirip yeniden paketler.</summary>
    private void Rewrite(Action<JsonNode> change)
    {
        var parts = new List<(string Name, byte[] Content)>();
        using (var zip = ZipFile.OpenRead(BackupPath))
        {
            foreach (var entry in zip.Entries)
            {
                using var stream = entry.Open();
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                parts.Add((entry.FullName, copy.ToArray()));
            }
        }

        var index = parts.FindIndex(part => part.Name == "manifest.json");
        var manifest = JsonNode.Parse(parts[index].Content)!;
        change(manifest);
        parts[index] = ("manifest.json", Encoding.UTF8.GetBytes(manifest.ToJsonString()));
        File.Delete(BackupPath);
        using var output = ZipFile.Open(BackupPath, ZipArchiveMode.Create);
        foreach (var (name, content) in parts)
        {
            using var stream = output.CreateEntry(name, CompressionLevel.NoCompression).Open();
            stream.Write(content);
        }
    }

    private sealed class Computer
    {
        private Computer(AccountService accounts) => Accounts = accounts;

        public AccountService Accounts { get; }

        public static async Task<Computer> StartAsync(string root, string name, TimeProvider clock)
        {
            var vaults = new AccountVaults(new FakeSecureKeyStore(), new FakeBootIdentity(), clock);
            var accounts = new AccountService(
                new JsonAccountRegistry(new MulipDataPaths(Path.Combine(root, name)), vaults), vaults, new PlainAccounts(new FakeSecureKeyStore(), clock), clock);
            await accounts.LoadAsync(TestContext.Current.CancellationToken);
            return new Computer(accounts);
        }

        public async Task<IPlainAccount> CreateAsync(PlainLock plainLock)
        {
            var created = await Accounts.CreatePlainAsync(new NewPlainAccount("Ada", plainLock), null);
            Assert.Equal(AccountError.None, created.Error);
            return created.Value!;
        }
    }
}
