using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Library;
using Mulip.Application.Notifications;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.PlainAccounts;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;
using Mulip.Tests.Shared;

namespace Mulip.SecurityTests;

/// <summary>Hesabı taşıma, ana anahtarını yenileme ve silme; gerçek şifreli dosyalar üzerinde, her adımda kesintiyle.</summary>
public sealed class AccountManagementTests : IDisposable
{
    private const string Password = "ana parola 1";
    private const string BackupPassword = "yedek parola 1";
    private const string Image = "JFIF GizliGorsel";

    private static readonly Credential MainPassword = new(CredentialKind.Password, Password);

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new() { Now = DateTimeOffset.UtcNow };
    private readonly Computer _computer;
    private readonly AccountBackups _backups;

    public AccountManagementTests()
    {
        _computer = new Computer(Path.Combine(_root, "asıl"), _clock);
        _backups = new AccountBackups(_clock);
        Directory.CreateDirectory(_computer.Disk);
    }

    private string BackupPath => Path.Combine(_root, "Ada.mylibrary");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Account_is_moved_with_everything_and_other_files_stay()
    {
        var session = await CreateAccountAsync();
        var old = session.Folder;
        await File.WriteAllTextAsync(Path.Combine(old, "notlarım.txt"), "benim", Token);
        await File.WriteAllTextAsync(Path.Combine(old, "Artwork", "tatil.jpg"), "benim", Token);

        var moved = await _computer.Accounts.MoveAsync(session, _computer.Disk, null, Token);

        Assert.Equal(AccountError.None, moved.Error);
        Assert.Equal(_computer.Disk, Path.GetDirectoryName(moved.Session.Folder));
        Assert.Equal((true, "Artwork/tatil.jpg, notlarım.txt"), (moved.OldFolder!.IsComplete, Names(moved.OldFolder.OtherFiles)));
        Assert.Equal(2, Directory.GetFiles(old, "*", SearchOption.AllDirectories).Length);
        Assert.Equal(["Artwork"], Directory.GetDirectories(old).Select(Path.GetFileName));
        await using (moved.Session)
        {
            await AssertContentAsync((IAccountSession)moved.Session);
            Assert.NotNull(((IAccountSession)moved.Session).CurrentDeviceId);
            Assert.True(moved.Session.RememberForNextStart());
        }

        // Parola sorulmadan devam etmek ve parolayla açmak yeni yerde de çalışır.
        var restarted = await _computer.RestartAsync();
        Assert.Equal(moved.Session.Folder, Assert.Single(restarted.Accounts).Folder);
        await using (var resumed = await restarted.TryResumeAsync(moved.Session.Id))
        {
            Assert.NotNull(resumed);
        }

        await using var opened = (await restarted.OpenAsync(moved.Session.Id, MainPassword)).Value!;
        await AssertContentAsync(opened);
    }

    /// <summary>"Beni hatırla" (1.1.2) taşınan hesapta sürer; ana anahtar yenilenince biter, kutunun işareti kalır.</summary>
    [Fact]
    public async Task Remembering_survives_a_move_and_ends_with_a_new_master_key()
    {
        var session = await CreateAccountAsync();
        Assert.True(await _computer.Accounts.SetPasswordRememberedAsync(session, remembers: true));
        await _computer.Accounts.SetAsksBeforeLockingAsync(session.Id, asks: false);
        var moved = await _computer.Accounts.MoveAsync(session, _computer.Disk, null, Token);
        await moved.Session.DisposeAsync();

        var restarted = await _computer.RestartAsync();
        var resumed = await restarted.TryResumeAsync(session.Id);
        Assert.Equal(moved.Session.Folder, resumed!.Folder);

        var (renewed, _) = await RenewAsync(resumed);
        Assert.Equal(AccountError.None, renewed.Error);
        await renewed.Session.DisposeAsync();
        Assert.DoesNotContain($"remember-{session.Id:N}", _computer.Keys.Secrets.Keys);

        restarted = await _computer.RestartAsync();
        Assert.True(Assert.Single(restarted.Accounts).RemembersPassword);
        Assert.False(restarted.AsksBeforeLocking(session.Id));
        Assert.Null(await restarted.TryResumeAsync(session.Id));
    }

    /// <summary>Her adımda elektrik kesilmiş gibi bütün bilgisayarın o anki kopyası yeniden başlatılır.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Power_loss_at_any_step_leaves_exactly_one_working_account(bool isRenewal)
    {
        var session = await CreateAccountAsync();
        var old = session.Folder;
        var copies = _computer.RecordEveryStep(Path.Combine(_root, "kesinti"));

        var change = isRenewal ? (await RenewAsync(session)).Change : await _computer.Accounts.MoveAsync(session, _computer.Disk, null, Token);
        _computer.StopRecording();

        Assert.Equal((AccountError.None, true, 0), (change.Error, change.OldFolder!.IsComplete, change.OldFolder.OtherFiles.Count));
        Assert.False(Directory.Exists(old));
        await change.Session.DisposeAsync();
        Assert.True(copies.Count > 12, $"{copies.Count}");
        var sides = new HashSet<bool>();
        foreach (var root in copies)
        {
            var restarted = new Computer(root, _clock);
            await restarted.Accounts.LoadAsync(Token);
            var entry = Assert.Single(restarted.Accounts.Accounts);
            sides.Add(Path.GetFileName(entry.Folder) == Path.GetFileName(old));

            await using var opened = (await restarted.Accounts.OpenAsync(session.Id, MainPassword)).Value!;
            Assert.NotNull(opened);
            await AssertContentAsync(opened);

            // Ne yarım kopya ne eski klasör kalır.
            Assert.Single(Directory.GetDirectories(root, "Mulip-*", SearchOption.AllDirectories));
            Assert.Empty((await restarted.Registry.LoadAsync(Token)).FoldersToRemove);
        }

        Assert.Equal(2, sides.Count);
    }

    [Theory]
    [InlineData(false, "copy", unchecked((int)0x80070070), AccountError.NotEnoughSpace)]
    [InlineData(false, "ready", unchecked((int)0x80070015), AccountError.StorageFailed)]
    [InlineData(false, "moved", unchecked((int)0x80070015), AccountError.StorageFailed)]
    [InlineData(true, "documents", unchecked((int)0x80070070), AccountError.NotEnoughSpace)]
    [InlineData(true, "file", unchecked((int)0x80070015), AccountError.StorageFailed)]
    [InlineData(true, "moved", unchecked((int)0x80070015), AccountError.StorageFailed)]
    public async Task Failure_before_the_switch_keeps_the_account_and_leaves_nothing_behind(bool isRenewal, string step, int code, AccountError expected)
    {
        await using var session = await CreateAccountAsync();
        var before = Snapshot(_computer.Paths.AccountsDirectory);
        _computer.Vaults.StepReached = reached =>
        {
            if (reached == step)
            {
                throw new IOException("disk", code);
            }
        };

        var change = isRenewal ? (await RenewAsync(session)).Change : await _computer.Accounts.MoveAsync(session, _computer.Disk, null, Token);

        Assert.Equal((expected, true), (change.Error, ReferenceEquals(session, change.Session)));
        Assert.Equal(before, Snapshot(_computer.Paths.AccountsDirectory));
        Assert.Empty(Directory.GetFileSystemEntries(_computer.Disk));
        await AssertContentAsync(session);
        Assert.Equal(session.Folder, Assert.Single(_computer.Accounts.Accounts).Folder);
    }

    [Fact]
    public async Task Moving_stops_when_cancelled_out_of_space_or_pointless()
    {
        await using var session = await CreateAccountAsync();
        var before = Snapshot(_computer.Paths.AccountsDirectory);
        using var cancel = new CancellationTokenSource();
        _computer.Vaults.StepReached = _ => cancel.Cancel();
        Assert.Equal(AccountError.Cancelled, (await _computer.Accounts.MoveAsync(session, _computer.Disk, null, cancel.Token)).Error);
        using var again = new CancellationTokenSource();
        _computer.Vaults.StepReached = _ => again.Cancel();
        Assert.Equal(AccountError.Cancelled, (await RenewAsync(session, again.Token)).Change.Error);

        _computer.Vaults.StepReached = null;
        _computer.Vaults.MeasureSpace = _ => 1000;
        Assert.Equal(AccountError.NotEnoughSpace, await MoveErrorAsync(_computer.Disk));
        Assert.Equal(AccountError.NotEnoughSpace, (await RenewAsync(session)).Change.Error);
        _computer.Vaults.MeasureSpace = _ => null;
        Assert.Equal(AccountError.SameFolder, await MoveErrorAsync(_computer.Paths.AccountsDirectory));
        Assert.Equal(AccountError.InsideAccount, await MoveErrorAsync(session.Folder));
        Assert.Equal(AccountError.InsideAccount, await MoveErrorAsync(Path.Combine(session.Folder, "Data")));
        Assert.Equal(AccountError.FolderMissing, await MoveErrorAsync(Path.Combine(_root, "yok")));

        Assert.Equal(before, Snapshot(_computer.Paths.AccountsDirectory));
        Assert.Empty(Directory.GetFileSystemEntries(_computer.Disk));
        await AssertContentAsync(session);

        async Task<AccountError> MoveErrorAsync(string parent) => (await _computer.Accounts.MoveAsync(session, parent, null, Token)).Error;
    }

    [Fact]
    public async Task Old_folder_is_used_again_when_the_new_disk_disappears_during_the_switch()
    {
        await using var session = await CreateAccountAsync();
        _computer.Registry.Saved = list =>
        {
            if (list.Accounts[0].Folder != session.Folder)
            {
                foreach (var header in Directory.GetFiles(_computer.Disk, "header", SearchOption.AllDirectories))
                {
                    File.Delete(header);
                }
            }
        };

        var moved = await _computer.Accounts.MoveAsync(session, _computer.Disk, null, Token);

        Assert.Equal((AccountError.StorageFailed, true), (moved.Error, ReferenceEquals(session, moved.Session)));
        Assert.Equal(session.Folder, Assert.Single(_computer.Accounts.Accounts).Folder);
        await AssertContentAsync(session);
    }

    /// <summary>Yeni disk takılı değilken eski klasör son sağlam kopya olabilir; silinmez.</summary>
    [Fact]
    public async Task Interrupted_move_keeps_the_old_folder_until_the_new_one_is_seen()
    {
        var session = await CreateAccountAsync();
        var old = session.Folder;
        string? interrupted = null;
        _computer.Registry.Saved = list =>
            interrupted ??= list.Accounts[0].Folder == old ? null : _computer.CopyTo(Path.Combine(_root, "yarım"));
        await (await _computer.Accounts.MoveAsync(session, _computer.Disk, null, Token)).Session.DisposeAsync();

        var restarted = new Computer(interrupted!, _clock);
        var copy = Path.Combine(restarted.Paths.AccountsDirectory, Path.GetFileName(old));
        var unplugged = $"{restarted.Disk}-çıkarıldı";
        Directory.Move(restarted.Disk, unplugged);
        await restarted.Accounts.LoadAsync(Token);
        Assert.True(File.Exists(Path.Combine(copy, "header")));

        Directory.Move(unplugged, restarted.Disk);
        Assert.Single((await restarted.RestartAsync()).Accounts);
        Assert.False(Directory.Exists(copy));
    }

    [Fact]
    public async Task Renewed_account_rejects_every_old_key_and_keeps_its_data()
    {
        var (session, oldRecoveryKey) = await CreateAccountWithKeyAsync();
        var oldFolder = Path.Combine(_root, "eski kopya");
        Computer.CopyFolder(session.Folder, oldFolder);
        var oldKey = ((AccountSession)session).Key.Bytes.ToArray();
        Assert.True(session.RememberForNextStart());
        var oldTicket = _computer.Keys.Secrets["session"];

        var (renewal, newRecoveryKey) = await RenewAsync(session);
        Assert.Equal(AccountError.None, renewal.Error);
        var renewed = (AccountSession)renewal.Session;
        Assert.False(renewed.Key.Bytes.SequenceEqual(oldKey));
        Assert.NotNull(renewed.CurrentDeviceId);
        Assert.DoesNotContain("session", _computer.Keys.Secrets.Keys);
        await AssertContentAsync(renewed);
        await renewed.DisposeAsync();

        // Eski anahtar hiçbir dosyada açık hâlde bulunmaz.
        foreach (var file in Directory.GetFiles(_computer.Root, "*", SearchOption.AllDirectories))
        {
            Assert.Equal(-1, (await File.ReadAllBytesAsync(file, Token)).AsSpan().IndexOf(oldKey));
        }

        // Üç yeni sır çalışır, eski kurtarma anahtarı ve eski oturum belirteci çalışmaz.
        foreach (var credential in new[] { MainPassword, new(CredentialKind.BackupPassword, BackupPassword), new(CredentialKind.RecoveryKey, newRecoveryKey) })
        {
            await using var opened = (await _computer.Accounts.OpenAsync(session.Id, credential)).Value!;
            await AssertContentAsync(opened);
        }

        Assert.Equal(AccountError.WrongCredential, (await _computer.Accounts.OpenAsync(session.Id, new(CredentialKind.RecoveryKey, oldRecoveryKey))).Error);
        _computer.Keys.Secrets["session"] = oldTicket;
        Assert.Null(await _computer.Accounts.TryResumeAsync(session.Id));

        // Eski başlık (eski parola zarflarıyla) yeni klasöre konsa da hesabı açmaz.
        foreach (var path in new[] { "header", Path.Combine("Recovery", "header") })
        {
            File.Copy(Path.Combine(oldFolder, "header"), Path.Combine(renewed.Folder, path), overwrite: true);
        }

        Assert.Equal(AccountError.DataDamaged, (await _computer.Accounts.OpenAsync(session.Id, MainPassword)).Error);
        Assert.Equal(AccountError.DataDamaged, (await _computer.Accounts.OpenAsync(session.Id, new(CredentialKind.RecoveryKey, oldRecoveryKey))).Error);
    }

    [Fact]
    public async Task Old_backups_still_open_and_merge_after_two_renewals()
    {
        var session = await CreateAccountAsync();
        var id = session.Id;
        Assert.True((await _backups.CreateAsync(session, BackupPath, BackupPassword, null, Token)).Succeeded);
        _clock.Now += TimeSpan.FromHours(1);
        using (var library = await LibraryOf(session))
        {
            await library.AddSongAsync(new SongDraft("Yedekten sonra", "", "3:00"));
        }

        for (var i = 0; i < 2; i++)
        {
            var (change, _) = await RenewAsync(session);
            Assert.Equal(AccountError.None, change.Error);
            session = (IAccountSession)change.Session;
        }

        await using var renewed = session;
        using (var backup = (await _backups.OpenAsync(BackupPath, BackupPassword, null, Token)).Value!)
        {
            var merge = await _backups.PrepareMergeAsync(session, backup, Token);
            Assert.Equal(BackupError.None, merge.Error);
            Assert.Equal(BackupError.None, await _backups.ApplyMergeAsync(session, merge.Value!, null, Token));
        }

        using (var library = await LibraryOf(session))
        {
            Assert.Equal(["GizliSarki", "Yedekten sonra"], library.Current.Songs.Select(song => song.Title).Order());
        }

        // Yedekten kurulan ikinci bilgisayar eski anahtardadır; yenilenmiş hesabın yedeğiyle yine birleşir.
        var newer = Path.Combine(_root, "yeni.mylibrary");
        Assert.True((await _backups.CreateAsync(session, newer, BackupPassword, null, Token)).Succeeded);
        var other = new Computer(Path.Combine(_root, "ikinci"), _clock);
        await using var there = await RestoreAsync(other, asNewAccount: false);
        Assert.Equal(id, there.Id);
        using var newerBackup = (await _backups.OpenAsync(newer, BackupPassword, null, Token)).Value!;
        var report = (await _backups.PrepareMergeAsync(there, newerBackup, Token)).Value!.Report;
        Assert.Equal(1, report.Counts.Single(count => count.Category == MergeCategory.Songs).Added);

        // Ayrı hesap olarak kurulan kopya eski hesabın soyunu taşımaz ve onunla karışmaz.
        File.Copy(newer, BackupPath, overwrite: true);
        await using var separate = await RestoreAsync(other, asNewAccount: true);
        Assert.Equal(BackupError.DifferentAccount, (await _backups.PrepareMergeAsync(separate, newerBackup, Token)).Error);
        Assert.Null(await ((AccountSession)separate).Vault.ReadAsync(VaultDocuments.FormerKeys, Token));
    }

    /// <summary>Kimliği aynı ama anahtarı hiç paylaşılmamış bir hesap, aynı hesap sayılmaz.</summary>
    [Fact]
    public async Task Same_identity_with_an_unrelated_key_is_not_merged()
    {
        await using var session = (AccountSession)await CreateAccountAsync();
        using var stranger = MasterKey.Generate();
        Assert.False(await KeyLineage.IsSharedAsync(
            session.Id, session.Key, session.Vault.ReadAsync, stranger, (_, _) => Task.FromResult<byte[]?>(null), Token));
        Assert.NotEqual(KeyLineage.IdOf(session.Key, session.Id), KeyLineage.IdOf(session.Key, Guid.NewGuid()));
    }

    [Fact]
    public async Task Renewal_is_refused_with_wrong_passwords_or_damaged_files()
    {
        await using var session = await CreateAccountAsync();
        Assert.Equal(AccountError.WrongCredential, (await _computer.Accounts.PrepareRenewalAsync(session, "yanlış parola", BackupPassword)).Error);
        Assert.Equal(AccountError.WrongCredential, (await _computer.Accounts.PrepareRenewalAsync(session, Password, "yanlış parola")).Error);

        using var pending = (await _computer.Accounts.PrepareRenewalAsync(session, Password, BackupPassword)).Value!;
        var image = Directory.GetFiles(Path.Combine(session.Folder, "Artwork"))[0];
        await File.WriteAllTextAsync(image, "bozuk", Token);
        var before = Snapshot(_computer.Paths.AccountsDirectory);
        Assert.Equal(AccountError.NeedsRepair, (await _computer.Accounts.PrepareRenewalAsync(session, Password, BackupPassword)).Error);
        Assert.Equal(AccountError.NeedsRepair, (await _computer.Accounts.RenewKeyAsync(session, pending, null, Token)).Error);
        Assert.Equal(before, Snapshot(_computer.Paths.AccountsDirectory));

        // Dosyası hiç bulunmayan görsel yenilemeyi engellemez; taşınacak bir şey yoktur.
        File.Delete(image);
        var change = await _computer.Accounts.RenewKeyAsync(session, pending, null, Token);
        Assert.Equal(AccountError.None, change.Error);
        await change.Session.DisposeAsync();
    }

    [Fact]
    public async Task Deleted_account_leaves_nothing_except_other_files_accounts_and_demo()
    {
        var first = await CreateAccountAsync();
        var second = await CreateAccountAsync("Can");
        var demo = Path.Combine(_computer.Paths.DemoDirectory, "library.json");
        Directory.CreateDirectory(_computer.Paths.DemoDirectory);
        await File.WriteAllTextAsync(demo, "demo", Token);
        await File.WriteAllTextAsync(Path.Combine(first.Folder, "fatura.pdf"), "benim", Token);
        first.RememberForNextStart();

        var (error, removal) = await _computer.Accounts.DeleteAsync(first);

        Assert.Equal((AccountError.None, true, "fatura.pdf"), (error, removal!.IsComplete, Names(removal.OtherFiles)));
        Assert.Equal([Path.Combine(first.Folder, "fatura.pdf")], Directory.GetFileSystemEntries(first.Folder));
        Assert.Equal("demo", await File.ReadAllTextAsync(demo, Token));
        Assert.Equal([$"device-{second.Id:N}"], _computer.Keys.Secrets.Keys);
        await AssertContentAsync(second);
        await second.DisposeAsync();

        var restarted = await _computer.RestartAsync();
        Assert.Equal(second.Id, Assert.Single(restarted.Accounts).Id);
        Assert.Null(await restarted.TryResumeAsync(second.Id));
        Assert.Equal(AccountError.NotAnAccount, (await restarted.AddFolderAsync(first.Folder)).Error);
    }

    [Fact]
    public async Task Interrupted_deletion_is_finished_at_the_next_start()
    {
        var session = await CreateAccountAsync();
        var copies = _computer.RecordEveryStep(Path.Combine(_root, "kesinti"));
        await _computer.Accounts.DeleteAsync(session);
        _computer.StopRecording();

        Assert.True(copies.Count > 12, $"{copies.Count}");
        var isDeleted = false;
        foreach (var root in copies)
        {
            var restarted = new Computer(root, _clock);
            await restarted.Accounts.LoadAsync(Token);
            Assert.False(isDeleted && restarted.Accounts.Accounts.Count > 0);
            isDeleted |= restarted.Accounts.Accounts.Count == 0;
            if (isDeleted)
            {
                Assert.Empty(Directory.GetFileSystemEntries(restarted.Paths.AccountsDirectory));
            }
            else
            {
                await using var opened = (await restarted.Accounts.OpenAsync(session.Id, MainPassword)).Value!;
                await AssertContentAsync(opened);
            }
        }

        Assert.True(isDeleted);
    }

    [Fact]
    public async Task Deletion_that_cannot_be_recorded_deletes_nothing()
    {
        await using var session = await CreateAccountAsync();
        var before = Snapshot(_computer.Paths.AccountsDirectory);
        _computer.Registry.Saving = () => throw new IOException("salt okunur");

        Assert.Equal((AccountError.StorageFailed, null), await _computer.Accounts.DeleteAsync(session));

        Assert.Equal(before, Snapshot(_computer.Paths.AccountsDirectory));
        await AssertContentAsync(session);
    }

    [Fact]
    public async Task File_in_use_is_deleted_at_the_next_start()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Açık dosya yalnız Windows'ta silinemez.");
        var session = await CreateAccountAsync();
        var image = Directory.GetFiles(Path.Combine(session.Folder, "Artwork"))[0];
        await using (File.OpenRead(image))
        {
            var (error, removal) = await _computer.Accounts.DeleteAsync(session);
            Assert.Equal((AccountError.None, false), (error, removal!.IsComplete));
            Assert.Equal([image], Directory.GetFiles(session.Folder, "*", SearchOption.AllDirectories));
        }

        Assert.Empty((await _computer.RestartAsync()).Accounts);
        Assert.False(Directory.Exists(session.Folder));
    }

    /// <summary>Kayıtlı klasörün yerinde artık başka bir hesap varsa veya klasör bağlantıyla dışarı gidiyorsa dokunulmaz.</summary>
    [Fact]
    public async Task Deletion_never_touches_another_account_or_a_linked_folder()
    {
        await using var first = await CreateAccountAsync();
        await using var second = await CreateAccountAsync("Can");
        var before = Snapshot(second.Folder);
        Assert.True((await _computer.Vaults.RemoveFolderAsync(first.Id, second.Folder)).IsComplete);
        Assert.Equal(before, Snapshot(second.Folder));

        Assert.SkipUnless(OperatingSystem.IsWindows(), "Bağlantı bölümü Windows komutuyla denenir.");
        var outside = Directory.CreateDirectory(Path.Combine(_root, "dışarıdaki")).FullName;
        var file = Path.Combine(outside, $"{Guid.NewGuid():D}.jpg.enc");
        await File.WriteAllTextAsync(file, "başka yerdeki dosya", Token);
        var artwork = Path.Combine(first.Folder, "Artwork");
        Directory.Delete(artwork, recursive: true);
        using (var link = Process.Start(new ProcessStartInfo("cmd", ["/c", "mklink", "/J", artwork, outside]) { CreateNoWindow = true })!)
        {
            await link.WaitForExitAsync(Token);
        }

        Assert.True(File.Exists(Path.Combine(artwork, Path.GetFileName(file))));
        var (_, removal) = await _computer.Accounts.DeleteAsync(first);
        Assert.Equal(["Artwork"], removal!.OtherFiles);
        Assert.True(File.Exists(file));
        Directory.Delete(artwork);
    }

    /// <summary>Mulip'in hesap klasörüne yazdığı her dosya tanınır; tanınmayan bir dosya silme ve taşımada geride kalırdı.</summary>
    [Fact]
    public async Task Every_file_written_by_the_app_is_recognised()
    {
        await using var session = await CreateAccountAsync();
        Assert.True((await _backups.CreateAsync(session, BackupPath, BackupPassword, null, Token)).Succeeded);
        using (var backup = (await _backups.OpenAsync(BackupPath, BackupPassword, null, Token)).Value!)
        {
            var merge = (await _backups.PrepareMergeAsync(session, backup, Token)).Value!;
            _backups.StepReached = _ => AssertAllKnown();
            Assert.Equal(BackupError.None, await _backups.ApplyMergeAsync(session, merge, null, Token));
        }

        await new NotificationLog(session.Documents, _clock).AddAsync(NoticeLevel.Info, "Mesaj");
        await session.Documents.SaveAsync(DocumentNames.SearchIndex, new OperationBook([]), Token);
        var songs = Directory.GetFiles(Path.Combine(session.Folder, "Data"), "songs.*")[0];
        await File.WriteAllTextAsync(songs, "bozuk", Token);
        await File.WriteAllTextAsync(Path.Combine(session.Folder, "Recovery", Path.GetFileName(songs)), "bozuk", Token);
        await ((AccountSession)session).Vault.PreserveDamagedAsync();
        Assert.NotEmpty(Directory.GetDirectories(Path.Combine(session.Folder, "Recovery"), "damaged-*"));
        Assert.NotEmpty(Directory.GetDirectories(Path.Combine(session.Folder, "Recovery"), "before-merge-*"));
        AssertAllKnown();

        void AssertAllKnown() => Assert.Empty(AccountFiles.List(session.Folder).Other);
    }

    [Theory]
    [InlineData("header", true)]
    [InlineData("History/2026/12/history-2026-12.0123456789abcdef0123456789abcdef.json.enc", true)]
    [InlineData("Data/songs.0123456789abcdef0123456789abcdef.json.enc.0123456789abcdef0123456789abcdef.tmp", true)]
    [InlineData("Data/songs.json.enc", false)]
    [InlineData("Belgeler/header", false)]
    [InlineData("Mulip-1/header", false)]
    [InlineData("Artwork/kapak.jpg.enc", false)]
    [InlineData("header.txt", false)]
    [InlineData("Music/01234567-89ab-cdef-0123-456789abcdef.mp3.enc", true)]
    [InlineData("Music/01234567-89ab-cdef-0123-456789abcdef.flac.enc.0123456789abcdef0123456789abcdef.tmp", true)]
    [InlineData("Videos/01234567-89ab-cdef-0123-456789abcdef.mp4.enc", true)]
    [InlineData("Canvas/01234567-89ab-cdef-0123-456789abcdef.mp4.enc", true)]
    [InlineData("Operations/work/0123456789abcdef0123456789abcdef.enc", true)]
    [InlineData("Music/01234567-89ab-cdef-0123-456789abcdef.flac", false)]
    [InlineData("Music/01234567-89ab-cdef-0123-456789abcdef.mp4.enc", false)]
    [InlineData("Music/tatil.mp3", false)]
    [InlineData("Operations/work/taslak.enc", false)]
    [InlineData("Operations/journal.json.bak", false)]
    public void Only_own_names_are_recognised(string path, bool expected)
    {
        var folder = Path.Combine(_root, "adlar");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, path))!);
        File.WriteAllText(Path.Combine(folder, path), "");
        Assert.Equal(expected, AccountFiles.List(folder).Own.Count == 1);
    }

    private async Task<(AccountChange Change, string RecoveryKey)> RenewAsync(IAccountSession session, CancellationToken cancellationToken = default)
    {
        using var pending = (await _computer.Accounts.PrepareRenewalAsync(session, Password, BackupPassword)).Value!;
        return (await _computer.Accounts.RenewKeyAsync(session, pending, null, cancellationToken), pending.RecoveryKey);
    }

    private async Task<IAccountSession> RestoreAsync(Computer computer, bool asNewAccount)
    {
        using var backup = (await _backups.OpenAsync(BackupPath, BackupPassword, null, Token)).Value!;
        using var pending = await _backups.PrepareRestoreAsync(
            backup, new RestoredAccount(asNewAccount, "Kopya", Password, BackupPassword), computer.Accounts.NewFolder(null));
        var created = await computer.Accounts.CreateAsync(pending, null, Token);
        Assert.Equal(AccountError.None, created.Error);
        return created.Value!;
    }

    private async Task<IAccountSession> CreateAccountAsync(string name = "Ada") => (await CreateAccountWithKeyAsync(name)).Session;

    /// <summary>Şarkı, görsel, söz, müzik, video, Canvas ve dinleme geçmişi olan hesap.</summary>
    private async Task<(IAccountSession Session, string RecoveryKey)> CreateAccountWithKeyAsync(string name = "Ada")
    {
        using var pending = (await _computer.Accounts.PrepareAsync(new NewAccount(name, Password, BackupPassword, ""), null)).Value!;
        var session = (await _computer.Accounts.CreateAsync(pending, null, Token)).Value!;
        using var library = await LibraryOf(session);
        var song = (await library.AddSongAsync(new SongDraft("GizliSarki", "GizliSanatci", "3:00"))).Id!.Value;
        var image = Guid.NewGuid();
        session.Artwork.Save(image, Encoding.UTF8.GetBytes(Image));
        await library.AddArtistImageAsync(library.ArtistOf(song).Id, image, asMain: true);
        var text = Guid.NewGuid();
        session.Lyrics.Save(text, Encoding.UTF8.GetBytes("GizliSoz"));
        var lyrics = new LyricsVersion { Id = Guid.NewGuid(), SongId = song, TextId = text, Order = 0, IsActive = true, LastModifiedAt = _clock.Now };
        Assert.True((await library.ReplaceAllAsync(library.Current with { Lyrics = [lyrics] })).Succeeded);
        await MediaSamples.AddAsync(session, library, song, _clock.Now);
        await session.Documents.SaveAsync("history-2026-12", new OperationBook([]), Token);
        return (session, pending.RecoveryKey);
    }

    private async Task AssertContentAsync(IAccountSession session)
    {
        using var library = await LibraryOf(session);
        Assert.Equal("GizliSarki", Assert.Single(library.Current.Songs).Title);
        using var image = new StreamReader(session.Artwork.Open(library.Current.ArtistImages[0].ArtworkId));
        Assert.Equal(Image, await image.ReadToEndAsync(Token));
        using var lyrics = new StreamReader(session.Lyrics.Open(library.Current.Lyrics[0].TextId));
        Assert.Equal("GizliSoz", await lyrics.ReadToEndAsync(Token));
        MediaSamples.AssertContent(session, library.Current);
        Assert.NotNull(await session.Documents.ReadAsync<OperationBook>("history-2026-12", Token));
        Assert.Empty(await session.Inspector.InspectAllAsync(Token));
    }

    private async Task<LibraryService> LibraryOf(IAccountSession session)
    {
        var library = new LibraryService(session.Library, _clock, artwork: session.Artwork, lyrics: session.Lyrics);
        await library.LoadAsync(Token);
        Assert.Equal(LibraryState.Ready, library.State);
        return library;
    }

    private static string Names(IEnumerable<string> paths) =>
        string.Join(", ", paths.Select(path => path.Replace('\\', '/')).Order(StringComparer.Ordinal));

    private static Dictionary<string, string> Snapshot(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
        .Where(file => !file.EndsWith(".lock", StringComparison.Ordinal))
        .ToDictionary(file => file, file => Convert.ToHexString(File.ReadAllBytes(file)));

    /// <summary>Veri klasörü, güvenli deposu ve ikinci diski olan bir bilgisayar.</summary>
    private sealed class Computer
    {
        private readonly TimeProvider _clock;

        public Computer(string root, TimeProvider clock)
        {
            (Root, _clock) = (root, clock);
            Paths = new MulipDataPaths(Path.Combine(root, "MulipData"));
            (Vaults, Registry, Accounts) = Start();
        }

        public string Root { get; }

        public string Disk => Path.Combine(Root, "Harici Disk");

        public MulipDataPaths Paths { get; }

        public FakeSecureKeyStore Keys { get; } = new();

        public AccountVaults Vaults { get; }

        public ObservedRegistry Registry { get; }

        public AccountService Accounts { get; }

        /// <summary>Uygulamanın kapanıp yeniden açılması.</summary>
        public async Task<AccountService> RestartAsync()
        {
            var accounts = Start().Accounts;
            await accounts.LoadAsync(Token);
            return accounts;
        }

        /// <summary>
        /// Her adımda ve kayıt defterinin her yazımında bilgisayarın tam kopyasını alır. Dosya başına yinelenen adımların ilk
        /// üçü ve sonra her yedincisi alınır.
        /// </summary>
        public List<string> RecordEveryStep(string target)
        {
            var copies = new List<string>();
            var counts = new Dictionary<string, int>();
            Vaults.StepReached = step =>
            {
                var count = counts[step] = counts.GetValueOrDefault(step) + 1;
                if (count <= 3 || count % 7 == 0)
                {
                    Copy();
                }
            };
            Registry.Saving = Copy;
            Registry.Saved = _ => Copy();
            return copies;

            void Copy() => copies.Add(CopyTo(Path.Combine(target, $"{copies.Count}")));
        }

        public void StopRecording() => (Vaults.StepReached, Registry.Saving, Registry.Saved) = (null, null, null);

        /// <summary>Kayıt defterindeki tam yollar da kopyayı gösterir.</summary>
        public string CopyTo(string target)
        {
            CopyFolder(Root, target);
            var registry = new MulipDataPaths(Path.Combine(target, "MulipData")).AccountRegistryFile;
            var list = new JsonAccountRegistry(Paths, Vaults).LoadAsync(Token).GetAwaiter().GetResult();
            File.WriteAllText(registry, JsonSerializer.Serialize(
                new
                {
                    SchemaVersion = 1,
                    Accounts = list.Accounts.Select(entry => entry with { Folder = Moved(entry.Folder) }),
                    FoldersToRemove = list.FoldersToRemove.Select(item => item with { Folder = Moved(item.Folder) }),
                },
                MulipJson.Options));
            return target;

            string Moved(string path) => Path.Combine(target, Path.GetRelativePath(Root, path));
        }

        public static void CopyFolder(string source, string target)
        {
            foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            {
                Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
            }

            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith(".lock", StringComparison.Ordinal)))
            {
                var copy = Path.Combine(target, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy);
            }
        }

        private (AccountVaults Vaults, ObservedRegistry Registry, AccountService Accounts) Start()
        {
            var vaults = new AccountVaults(Keys, new FakeBootIdentity(), _clock);
            var registry = new ObservedRegistry(new JsonAccountRegistry(Paths, vaults));
            return (vaults, registry, new AccountService(registry, vaults, new PlainAccounts(Keys, _clock), _clock));
        }
    }

    private sealed class ObservedRegistry(IAccountRegistry inner) : IAccountRegistry
    {
        public Action? Saving { get; set; }

        public Action<AccountList>? Saved { get; set; }

        public Task<AccountList> LoadAsync(CancellationToken cancellationToken = default) => inner.LoadAsync(cancellationToken);

        public async Task SaveAsync(AccountList list, CancellationToken cancellationToken = default)
        {
            Saving?.Invoke();
            await inner.SaveAsync(list, cancellationToken);
            Saved?.Invoke(list);
        }

        public string FolderForNewAccount(string? parentFolder) => inner.FolderForNewAccount(parentFolder);
    }
}
