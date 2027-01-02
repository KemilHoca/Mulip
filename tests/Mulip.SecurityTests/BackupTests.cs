using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Notifications;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.PlainAccounts;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Diagnostics;
using Mulip.Infrastructure.Storage;
using Mulip.Tests.Shared;

namespace Mulip.SecurityTests;

/// <summary>Yedekleme, geri yükleme ve birleştirme; gerçek şifreli dosyalar üzerinde.</summary>
public sealed class BackupTests : IDisposable
{
    private const string Password = "ana parola 1";
    private const string BackupPassword = "yedek parola 1";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new() { Now = DateTimeOffset.UtcNow };
    private readonly AccountBackups _backups;

    public BackupTests() => _backups = new AccountBackups(_clock);

    private string BackupPath => Path.Combine(_root, "Ada.mylibrary");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Backup_holds_everything_and_reveals_nothing_without_the_password()
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        var progress = new Recorder();

        var result = await _backups.CreateAsync(session, BackupPath, BackupPassword, progress, Token);

        Assert.Equal((BackupError.None, 0), (result.Error, result.Skipped));
        Assert.Equal(new FileInfo(BackupPath).Length, result.Size);
        Assert.Equal(progress.Values.Order(), progress.Values);
        Assert.Equal(1, progress.Values[^1], 3);
        var estimate = await _backups.EstimateAsync(session, BackupPath);
        Assert.InRange(result.Size, 1, estimate.Needed);

        var content = await File.ReadAllBytesAsync(BackupPath, Token);
        foreach (var secret in new[] { "Gizli", "fLaC", "ftyp", ".flac", "JFIF", "history-", "songs", "artwork", Password, BackupPassword })
        {
            Assert.Equal(-1, content.AsSpan().IndexOf(Encoding.UTF8.GetBytes(secret)));
        }

        using var opened = await OpenBackupAsync();
        Assert.Equal(("Ada", session.Id), (opened.AccountName, opened.AccountId));
        Assert.Empty(await session.Inspector.InspectAllAsync(Token));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp"));
    }

    [Fact]
    public async Task Notifications_and_window_place_are_encrypted_and_stay_on_this_computer()
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        await new NotificationLog(session.Documents, _clock).AddAsync(NoticeLevel.Info, "Gizli Şarkı silindi");
        await session.Documents.SaveAsync(DocumentNames.Window, new NotificationBook([]), Token);
        Assert.DoesNotContain(
            Directory.GetFiles(session.Folder, "*", SearchOption.AllDirectories),
            file => Path.GetFileName(file) != "session.lock" && File.ReadAllBytes(file).AsSpan().IndexOf("Gizli"u8) >= 0);

        await BackUpAsync(session);
        using (var reader = BackupReader.Open(BackupPath, BackupPassword))
        {
            Assert.Contains(VaultDocuments.Settings, reader.Documents);
            Assert.DoesNotContain(reader.Documents, DocumentNames.DeviceOnly.Contains);
        }

        Assert.Single((await session.Documents.ReadAsync<NotificationBook>(DocumentNames.Notifications, Token))!.Items);
    }

    [Fact]
    public async Task Error_log_holds_no_secret_after_failed_backup_and_wrong_password()
    {
        var logs = Path.Combine(_root, "Logs");
        Errors.Use(new ErrorLog(logs, "1.0", _clock));
        try
        {
            var (_, session) = await CreateAccountAsync();
            await using var account = session;
            await _backups.CreateAsync(session, BackupPath, "yanlış parola 9", null, Token);
            await _backups.CreateAsync(session, Path.Combine(_root, "olmayan klasör", "Ada.mylibrary"), BackupPassword, null, Token);
            await session.VerifyAsync(new(CredentialKind.Password, "yanlış parola 9"));
            Errors.Report("backup", new IOException($"{BackupPassword} {session.Folder}"));

            var log = string.Concat(Directory.GetFiles(logs).Select(File.ReadAllText));
            Assert.Contains("System.IO.IOException", log);
            Assert.All(
                new[] { Password, BackupPassword, "yanlış parola", "Gizli", "olmayan", "Ada", session.Folder, Path.GetFileName(session.Folder) },
                secret => Assert.DoesNotContain(secret, log));
        }
        finally
        {
            Errors.Use(null);
        }
    }

    [Fact]
    public async Task Old_backup_opens_with_the_old_backup_password_after_passwords_change()
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        await BackUpAsync(session);

        await session.ChangePasswordAsync(CredentialKind.Password, new(CredentialKind.Password, Password), "yeni ana parola");
        await session.ChangePasswordAsync(CredentialKind.BackupPassword, new(CredentialKind.BackupPassword, BackupPassword), "yeni yedek parola");

        (await OpenBackupAsync()).Dispose();
        Assert.Equal(BackupError.WrongPassword, (await _backups.OpenAsync(BackupPath, "yeni yedek parola", null, Token)).Error);
        Assert.Equal(BackupError.WrongPassword, (await _backups.OpenAsync(BackupPath, Password, null, Token)).Error);
        Assert.Equal(BackupError.WrongPassword, (await _backups.CreateAsync(session, BackupPath, BackupPassword, null, Token)).Error);
        Assert.Equal(BackupError.None, (await _backups.CreateAsync(session, BackupPath, "yeni yedek parola", null, Token)).Error);
    }

    [Fact]
    public async Task Same_account_is_rebuilt_on_another_computer_with_new_secrets()
    {
        var (_, session) = await CreateAccountAsync();
        var id = session.Id;
        await using (session)
        {
            await BackUpAsync(session);
        }

        var other = new Computer(_root, "ikinci", _clock);
        var (restored, recoveryKey) = await RestoreAsync(other, new RestoredAccount(false, "", "baska ana parola", ""));
        await using (restored)
        {
            Assert.Equal(id, restored.Id);
            await AssertContentAsync(restored);
            Assert.Empty(await restored.Inspector.InspectAllAsync(Token));
        }

        foreach (var credential in new Credential[]
        {
            new(CredentialKind.Password, "baska ana parola"),
            new(CredentialKind.BackupPassword, BackupPassword),
            new(CredentialKind.RecoveryKey, recoveryKey),
        })
        {
            await using var opened = (await other.Accounts.OpenAsync(id, credential)).Value!;
            Assert.NotNull(opened);
        }

        Assert.Equal(AccountError.WrongCredential, (await other.Accounts.OpenAsync(id, new(CredentialKind.Password, Password))).Error);
    }

    [Fact]
    public async Task New_account_gets_its_own_identity_and_keys()
    {
        var (computer, session) = await CreateAccountAsync();
        await using var account = session;
        await BackUpAsync(session);

        var (restored, _) = await RestoreAsync(computer, new RestoredAccount(true, "Kopya", "kopya ana parola", "kopya yedek parola"));
        await using (restored)
        {
            Assert.NotEqual(session.Id, restored.Id);
            Assert.Equal("Kopya", restored.Profile.Name);
            Assert.False(((AccountSession)restored).Key.Bytes.SequenceEqual(((AccountSession)session).Key.Bytes));
            await AssertContentAsync(restored);

            // Eski cihaz kayıtları taşınmaz; yalnız bu bilgisayar vardır.
            Assert.Equal(restored.CurrentDeviceId, Assert.Single(restored.Devices).Id);
            Assert.Empty(await restored.Inspector.InspectAllAsync(Token));

            // Ayrı hesabın yedeği eski hesaba karışmaz.
            var path = Path.Combine(_root, "kopya.mylibrary");
            Assert.True((await _backups.CreateAsync(restored, path, "kopya yedek parola", null, Token)).Succeeded);
            using var backup = (await _backups.OpenAsync(path, "kopya yedek parola", null, Token)).Value!;
            Assert.Equal(BackupError.DifferentAccount, (await _backups.PrepareMergeAsync(session, backup, Token)).Error);
        }

        Assert.Equal(2, computer.Accounts.Accounts.Count);
    }

    [Fact]
    public async Task Changes_made_on_two_computers_are_merged()
    {
        var (_, here) = await CreateAccountAsync();
        await using var account = here;
        await BackUpAsync(here);
        var (there, _) = await RestoreAsync(new Computer(_root, "ikinci", _clock), new RestoredAccount(false, "", Password, ""));
        await using (there)
        {
            _clock.Now += TimeSpan.FromHours(1);
            using var library = await LibraryOf(there);
            await library.AddSongAsync(new SongDraft("Orada eklendi", "Yeni Sanatçı", "3:00"));
            var image = Guid.NewGuid();
            there.Artwork.Save(image, Encoding.UTF8.GetBytes("yeni görsel"));
            await library.AddArtistImageAsync(library.Current.Artists.Single(artist => artist.Name == "Yeni Sanatçı").Id, image, asMain: true);
            await AddListeningAsync(there, library.Current.Songs[0].Id);
            await there.UpdateProfileAsync("Ada Yeni", "");
            await BackUpAsync(there);
        }

        using (var library = await LibraryOf(here))
        {
            await library.AddSongAsync(new SongDraft("Burada eklendi", "", "3:00"));
        }

        using var backup = await OpenBackupAsync();
        var merge = (await _backups.PrepareMergeAsync(here, backup, Token)).Value!;
        Assert.Equal(1, merge.Report.Counts.Single(count => count.Category == MergeCategory.Songs).Added);
        using (var untouched = await LibraryOf(here))
        {
            Assert.DoesNotContain(untouched.Current.Songs, song => song.Title == "Orada eklendi");
        }

        Assert.Equal(BackupError.None, await _backups.ApplyMergeAsync(here, merge, null, Token));

        using var merged = await LibraryOf(here);
        Assert.Equal(["Burada eklendi", "GizliSarki", "Orada eklendi"], merged.Current.Songs.Select(song => song.Title).Order());
        Assert.Equal("Ada Yeni", here.Profile.Name);
        var history = new ListeningHistory(here.Documents);
        await history.LoadAsync(Token);
        Assert.Equal(2, history.Events.Count);
        Assert.Empty(await here.Inspector.InspectAllAsync(Token));

        // Aynı yedek ikinci kez hiçbir belgeyi değiştirmez.
        var revision = ((AccountSession)here).Vault.Revision;
        var again = (await _backups.PrepareMergeAsync(here, backup, Token)).Value!;
        Assert.False(again.Report.HasChanges);
        Assert.Equal(BackupError.None, await _backups.ApplyMergeAsync(here, again, null, Token));
        Assert.Equal(revision, ((AccountSession)here).Vault.Revision);
        Assert.Single(Directory.GetDirectories(Path.Combine(here.Folder, "Recovery"), "before-merge-*"));
    }

    /// <summary>Birleştirmenin her adımında elektrik kesilmiş gibi klasörün o anki kopyası açılır.</summary>
    [Fact]
    public async Task Power_loss_at_any_merge_step_leaves_one_complete_account()
    {
        var (here, backup) = await PrepareMergeScenarioAsync();
        await using var account = here;
        using var opened = backup;
        var copies = new List<(string Step, string Folder)>();
        var isCommitted = false;
        ((AccountSession)here).Vault.StepReached = step => Copy($"vault-{step}");
        _backups.StepReached = Copy;

        var merge = (await _backups.PrepareMergeAsync(here, backup, Token)).Value!;
        Assert.Equal(BackupError.None, await _backups.ApplyMergeAsync(here, merge, null, Token));

        Assert.True(isCommitted);
        Assert.Contains(copies, copy => copy.Step == "staging");
        Assert.Contains(copies, copy => copy.Step == "vault-journal");
        foreach (var (step, folder) in copies)
        {
            var computer = new Computer(_root, $"kesinti-{copies.IndexOf((step, folder))}", _clock);
            Assert.Equal(AccountError.None, (await computer.Accounts.AddFolderAsync(folder)).Error);
            await using var reopened = (await computer.Accounts.OpenAsync(here.Id, new(CredentialKind.Password, Password))).Value!;
            using var library = await LibraryOf(reopened);
            var titles = library.Current.Songs.Select(song => song.Title).Order().ToList();
            string[] expected = IsAfterCommit(step) ? ["Orada eklendi"] : ["GizliSarki"];
            Assert.True(expected.SequenceEqual(titles), $"{step}: {string.Join(", ", titles)}");
            Assert.Equal(IsAfterCommit(step) ? "Ada Yeni" : "Ada", reopened.Profile.Name);

            _ = reopened.Inspector.TakeStartupFindings();
            Assert.Empty(await reopened.Inspector.InspectAllAsync(Token));
            MediaSamples.AssertContent(reopened, library.Current);
            Assert.DoesNotContain(Directory.GetDirectories(Path.Combine(folder, "Operations")), path => Path.GetFileName(path) != "work");
            Assert.False(File.Exists(Path.Combine(folder, "Operations", "merge.json")));
        }

        void Copy(string step)
        {
            isCommitted |= step == "commit";
            var target = Path.Combine(_root, $"kopya-{copies.Count}");
            CopyFolder(here.Folder, target);
            copies.Add((step, target));
        }

        static bool IsAfterCommit(string step) => step is "vault-manifest" or "vault-manifest-mirror" or "commit";
    }

    [Theory]
    [InlineData("staging")]
    [InlineData("snapshot")]
    [InlineData("journal")]
    [InlineData("file")]
    public async Task Failed_merge_leaves_every_file_as_it_was(string failingStep)
    {
        var (here, backup) = await PrepareMergeScenarioAsync();
        await using var account = here;
        using var opened = backup;
        var before = Snapshot(here.Folder);
        _backups.StepReached = step =>
        {
            if (step == failingStep)
            {
                throw new IOException("disk dolu", unchecked((int)0x80070070));
            }
        };

        var merge = (await _backups.PrepareMergeAsync(here, backup, Token)).Value!;
        Assert.Equal(BackupError.NotEnoughSpace, await _backups.ApplyMergeAsync(here, merge, null, Token));

        Assert.Equal(before, Snapshot(here.Folder));
        Assert.Empty(await here.Inspector.InspectAllAsync(Token));
    }

    [Fact]
    public async Task Merge_stops_when_cancelled_or_out_of_space()
    {
        var (here, backup) = await PrepareMergeScenarioAsync();
        await using var account = here;
        using var opened = backup;
        var before = Snapshot(here.Folder);
        var merge = (await _backups.PrepareMergeAsync(here, backup, Token)).Value!;

        using var cancel = new CancellationTokenSource();
        _backups.StepReached = step => cancel.Cancel();
        Assert.Equal(BackupError.Cancelled, await _backups.ApplyMergeAsync(here, merge, null, cancel.Token));
        Assert.Equal(before, Snapshot(here.Folder));

        _backups.StepReached = null;
        _backups.MeasureSpace = _ => (1000, false);
        Assert.Equal(BackupError.NotEnoughSpace, await _backups.ApplyMergeAsync(here, merge, null, Token));
        Assert.Equal(before, Snapshot(here.Folder));
    }

    [Theory]
    [InlineData("file")]
    [InlineData("written")]
    [InlineData("verified")]
    public async Task Failed_or_cancelled_backup_keeps_the_old_file_and_leaves_nothing_behind(string failingStep)
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        await File.WriteAllTextAsync(BackupPath, "önceki yedek", Token);
        using var cancel = new CancellationTokenSource();

        _backups.StepReached = step => Stop(step, () => throw new IOException("kablo çıktı"));
        Assert.Equal(BackupError.StorageFailed, (await _backups.CreateAsync(session, BackupPath, BackupPassword, null, Token)).Error);
        _backups.StepReached = step => Stop(step, cancel.Cancel);
        Assert.Equal(BackupError.Cancelled, (await _backups.CreateAsync(session, BackupPath, BackupPassword, null, cancel.Token)).Error);

        Assert.Equal("önceki yedek", await File.ReadAllTextAsync(BackupPath, Token));
        Assert.Equal([BackupPath], Directory.GetFiles(_root));

        void Stop(string step, Action action)
        {
            if (step == failingStep)
            {
                action();
            }
        }
    }

    /// <summary>Harici disk yarıda çıkarılmış gibi hesabın başlığı kaybolur.</summary>
    [Fact]
    public async Task Losing_the_account_disk_stops_backup_and_merge()
    {
        var (here, backup) = await PrepareMergeScenarioAsync();
        await using var account = here;
        using var opened = backup;
        var merge = (await _backups.PrepareMergeAsync(here, backup, Token)).Value!;
        var headers = new[] { Path.Combine(here.Folder, "header"), Path.Combine(here.Folder, "Recovery", "header") }.ToDictionary(path => path, File.ReadAllBytes);
        var lost = 0;
        here.StorageLost += (_, _) => lost++;
        _backups.StepReached = _ => headers.Keys.ToList().ForEach(File.Delete);

        var other = Path.Combine(_root, "diger.mylibrary");
        Assert.Equal(BackupError.StorageFailed, (await _backups.CreateAsync(here, other, BackupPassword, null, Token)).Error);
        Assert.Equal(BackupError.StorageFailed, await _backups.ApplyMergeAsync(here, merge, null, Token));
        Assert.True(lost > 0);
        Assert.Equal([BackupPath], Directory.GetFiles(_root));

        // Disk geri gelince hesap önceki hâliyle açılır.
        _backups.StepReached = null;
        foreach (var (path, content) in headers)
        {
            await File.WriteAllBytesAsync(path, content, Token);
        }

        using var library = await LibraryOf(here);
        Assert.Equal("GizliSarki", Assert.Single(library.Current.Songs).Title);
        Assert.Empty(await here.Inspector.InspectAllAsync(Token));
    }

    [Fact]
    public async Task Backup_is_refused_before_writing_when_it_cannot_fit()
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;

        _backups.MeasureSpace = _ => (10, false);
        Assert.Equal(BackupError.NotEnoughSpace, (await _backups.CreateAsync(session, BackupPath, BackupPassword, null, Token)).Error);
        _backups.MeasureSpace = _ => (long.MaxValue, true);
        Assert.True((await _backups.CreateAsync(session, BackupPath, BackupPassword, null, Token)).Succeeded);
        Assert.Equal(
            BackupError.InsideAccount,
            (await _backups.CreateAsync(session, Path.Combine(session.Folder, "a.mylibrary"), BackupPassword, null, Token)).Error);
    }

    [Fact]
    public async Task Missing_or_damaged_image_is_reported_but_does_not_block_the_backup()
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        var image = Directory.GetFiles(Path.Combine(session.Folder, "Artwork"))[0];
        await File.WriteAllTextAsync(image, "bozuk", Token);

        var result = await _backups.CreateAsync(session, BackupPath, BackupPassword, null, Token);

        Assert.Equal((BackupError.None, 1), (result.Error, result.Skipped));

        // Görseli hiçbir yerde olmayan kayıt raporda görünür.
        File.Delete(image);
        using var backup = await OpenBackupAsync();
        var merge = (await _backups.PrepareMergeAsync(session, backup, Token)).Value!;
        Assert.Equal(1, merge.Report.Counts.Single(count => count.Category == MergeCategory.Images).Failed);
    }

    [Fact]
    public async Task Account_with_an_unreadable_library_is_not_backed_up()
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        foreach (var file in Directory.GetFiles(session.Folder, "songs.*.enc", SearchOption.AllDirectories))
        {
            await File.WriteAllTextAsync(file, "bozuk", Token);
        }

        Assert.Equal(BackupError.AccountDamaged, (await _backups.CreateAsync(session, BackupPath, BackupPassword, null, Token)).Error);
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public async Task Any_changed_byte_is_rejected_or_harmless()
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        await BackUpAsync(session);
        var original = await File.ReadAllBytesAsync(BackupPath, Token);
        var random = new Random(1);
        var copy = Path.Combine(_root, "bozuk.mylibrary");
        var rejected = 0;
        for (var i = 0; i < 60; i++)
        {
            var content = (byte[])original.Clone();
            content[random.Next(content.Length)] ^= (byte)(1 << random.Next(8));
            await File.WriteAllBytesAsync(copy, content, Token);
            var result = await _backups.OpenAsync(copy, BackupPassword, null, Token);
            using var opened = result.Value;
            if (result.Error != BackupError.None)
            {
                rejected++;
                continue;
            }

            // Değişen bayt ZIP'in tarih gibi bir alanındaysa içerik yine tam ve doğrudur.
            Assert.Equal(BackupError.None, (await _backups.PrepareMergeAsync(session, opened!, Token)).Error);
        }

        Assert.True(rejected > 40, $"Reddedilen: {rejected}");
    }

    [Fact]
    public async Task Truncated_file_is_never_accepted()
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        await BackUpAsync(session);
        var original = await File.ReadAllBytesAsync(BackupPath, Token);
        var copy = Path.Combine(_root, "yarim.mylibrary");
        for (var length = 0; length < original.Length; length += Math.Max(1, original.Length / 40))
        {
            await File.WriteAllBytesAsync(copy, original[..length], Token);
            Assert.Contains((await _backups.OpenAsync(copy, BackupPassword, null, Token)).Error, new[] { BackupError.NotABackup, BackupError.Damaged });
        }

        await File.WriteAllBytesAsync(copy, original[..^1], Token);
        Assert.Equal(BackupError.Damaged, (await _backups.OpenAsync(copy, BackupPassword, null, Token)).Error);
    }

    [Fact]
    public async Task Missing_extra_repeated_or_swapped_parts_are_rejected()
    {
        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        await BackUpAsync(session);

        await AssertRejectedAsync(parts => parts.RemoveAt(2));
        await AssertRejectedAsync(parts => parts.RemoveAll(part => part.Name == BackupFormat.ManifestEntry));
        await AssertRejectedAsync(parts => parts.Add(("files/999999", [1, 2, 3])));
        await AssertRejectedAsync(parts => parts.Add(parts[1]));
        await AssertRejectedAsync(parts => parts.Add(("../../kacak.txt", [1])));
        await AssertRejectedAsync(parts =>
        {
            var (first, second) = (parts[1], parts[2]);
            (parts[1], parts[2]) = ((first.Name, second.Content), (second.Name, first.Content));
        });
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(_root)!, "kacak.txt")));

        async Task AssertRejectedAsync(Action<List<(string Name, byte[] Content)>> change)
        {
            var copy = Path.Combine(_root, "degisik.mylibrary");
            Rewrite(BackupPath, copy, change);
            Assert.Equal(BackupError.Damaged, (await _backups.OpenAsync(copy, BackupPassword, null, Token)).Error);
        }
    }

    [Fact]
    public async Task Other_files_and_newer_versions_are_explained()
    {
        var other = Path.Combine(_root, "baska.mylibrary");
        await File.WriteAllTextAsync(other, "müzik değil", Token);
        Assert.Equal(BackupError.NotABackup, (await _backups.OpenAsync(other, BackupPassword, null, Token)).Error);

        using (var zip = ZipFile.Open(Path.Combine(_root, "duz.mylibrary"), ZipArchiveMode.Create))
        {
            zip.CreateEntry("okubeni.txt");
        }

        Assert.Equal(BackupError.NotABackup, (await _backups.OpenAsync(Path.Combine(_root, "duz.mylibrary"), BackupPassword, null, Token)).Error);
        Assert.Equal(BackupError.StorageFailed, (await _backups.OpenAsync(Path.Combine(_root, "yok.mylibrary"), BackupPassword, null, Token)).Error);

        var (_, session) = await CreateAccountAsync();
        await using var account = session;
        await BackUpAsync(session);
        var newer = Path.Combine(_root, "yeni.mylibrary");
        Rewrite(BackupPath, newer, parts => parts[0] = (parts[0].Name,
            Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(parts[0].Content).Replace("\"formatVersion\": 2", "\"formatVersion\": 3"))));
        Assert.Equal(BackupError.NewerVersion, (await _backups.OpenAsync(newer, BackupPassword, null, Token)).Error);
    }

    [Fact]
    public async Task Cancelled_restore_leaves_no_folder_and_no_account()
    {
        var (_, session) = await CreateAccountAsync();
        await using (session)
        {
            await BackUpAsync(session);
        }

        var other = new Computer(_root, "ikinci", _clock);
        using var backup = await OpenBackupAsync();
        using var pending = await _backups.PrepareRestoreAsync(backup, new RestoredAccount(false, "", Password, ""), other.Accounts.NewFolder(null));
        using var cancel = new CancellationTokenSource();
        var created = await other.Accounts.CreateAsync(pending, new Callback(_ => cancel.Cancel()), cancel.Token);

        Assert.Equal(AccountError.Cancelled, created.Error);
        Assert.Empty(other.Accounts.Accounts);
        Assert.Empty(Directory.GetDirectories(other.Paths.AccountsDirectory));
    }

    /// <summary>4 GB sınırını aşan tek dosya: içerik belleğe alınmaz ve ZIP64 doğru okunur. Yalnız istenince çalışır.</summary>
    [Fact]
    public async Task Very_large_files_are_streamed()
    {
        Assert.SkipUnless(
            long.TryParse(Environment.GetEnvironmentVariable("MULIP_LARGE_BACKUP_GB"), out var gigabytes), "MULIP_LARGE_BACKUP_GB tanımlı değil.");
        var (_, session) = await CreateAccountAsync();
        await using var account = (AccountSession)session;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await using (var stream = new FileStream(BackupPath, FileMode.CreateNew, FileAccess.ReadWrite))
        using (var writer = new BackupWriter(stream, new BackupHeader
        {
            Format = BackupFormat.Name,
            FormatVersion = BackupFormat.BasicVersion,
            AccountId = account.Id,
            CreatedAt = _clock.Now,
            BackupPassword = account.Header.BackupPassword,
        }))
        {
            await writer.AddAsync(BackupFileKind.Artwork, "", Guid.NewGuid(), new PatternStream(5L << 30), null, Token);
            for (var left = gigabytes - 5; left > 0; left--)
            {
                await writer.AddAsync(BackupFileKind.Artwork, "", Guid.NewGuid(), new PatternStream(1L << 30), null, Token);
            }

            writer.Finish(account.Key, account.Id, _clock.Now, "Ada");
        }

        var written = watch.Elapsed;
        using (var reader = BackupReader.Open(BackupPath, BackupPassword))
        {
            await reader.VerifyAsync(null, Token);
        }

        var peak = System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 >> 20;
        TestContext.Current.SendDiagnosticMessage($"{gigabytes} GB: yazma {written:mm\\:ss}, doğrulama {watch.Elapsed - written:mm\\:ss}, en yüksek bellek {peak} MB");
        await File.WriteAllTextAsync(
            Path.Combine(Path.GetTempPath(), "mulip-large-backup.txt"),
            $"{gigabytes} GB: yazma {written:mm\\:ss}, doğrulama {watch.Elapsed - written:mm\\:ss}, en yüksek bellek {peak} MB", Token);
        Assert.True(peak < 1024, $"Bellek: {peak} MB");
    }

    /// <summary>Şarkı, kapak, söz, müzik, video, Canvas, geçmiş ve ayarı olan hesap.</summary>
    private async Task<(Computer Computer, IAccountSession Session)> CreateAccountAsync()
    {
        var computer = new Computer(_root, "ilk", _clock);
        using var pending = (await computer.Accounts.PrepareAsync(new NewAccount("Ada", Password, BackupPassword, ""), null)).Value!;
        var session = (await computer.Accounts.CreateAsync(pending)).Value!;
        using var library = await LibraryOf(session);
        var song = (await library.AddSongAsync(new SongDraft("GizliSarki", "GizliSanatci", "3:00"))).Id!.Value;
        var image = Guid.NewGuid();
        session.Artwork.Save(image, Encoding.UTF8.GetBytes("JFIF GizliGorsel"));
        await library.AddArtistImageAsync(library.ArtistOf(song).Id, image, asMain: true);
        var text = Guid.NewGuid();
        session.Lyrics.Save(text, Encoding.UTF8.GetBytes("GizliSoz"));
        var lyrics = new LyricsVersion { Id = Guid.NewGuid(), SongId = song, TextId = text, Order = 0, IsActive = true, LastModifiedAt = _clock.Now };
        Assert.True((await library.ReplaceAllAsync(library.Current with { Lyrics = [lyrics] })).Succeeded);
        await MediaSamples.AddAsync(session, library, song, _clock.Now);
        await AddListeningAsync(session, song);
        await session.Preferences.SaveAsync(AppPreferences.Default with { Theme = ThemeMode.Light }, Token);
        return (computer, session);
    }

    /// <summary>Yedekte ilk şarkı kalıcı silinmiş, görselli yeni bir şarkı eklenmiş ve profil değişmiştir.</summary>
    private async Task<(IAccountSession Here, IOpenedBackup Backup)> PrepareMergeScenarioAsync()
    {
        var (_, here) = await CreateAccountAsync();
        await BackUpAsync(here);
        var (there, _) = await RestoreAsync(new Computer(_root, "ikinci", _clock), new RestoredAccount(false, "", Password, ""));
        await using (there)
        {
            _clock.Now += TimeSpan.FromHours(1);
            using var library = await LibraryOf(there);
            await library.MoveToTrashAsync(library.Current.Songs[0].Id);
            await library.EmptyTrashAsync();
            var song = (await library.AddSongAsync(new SongDraft("Orada eklendi", "Yeni", "3:00"))).Id!.Value;
            for (var i = 0; i < 2; i++)
            {
                var image = Guid.NewGuid();
                there.Artwork.Save(image, Encoding.UTF8.GetBytes($"görsel {i}"));
                await library.AddArtistImageAsync(library.ArtistOf(song).Id, image, asMain: true);
            }

            await MediaSamples.AddAsync(there, library, song, _clock.Now);

            await there.UpdateProfileAsync("Ada Yeni", "");
            await BackUpAsync(there);
        }

        return (here, await OpenBackupAsync());
    }

    private async Task AssertContentAsync(IAccountSession session)
    {
        using var library = await LibraryOf(session);
        var song = Assert.Single(library.Current.Songs);
        Assert.Equal(("GizliSarki", "GizliSanatci"), (song.Title, library.ArtistOf(song.Id).Name));
        Assert.Equal("JFIF GizliGorsel", Read(session.Artwork, library.Current.ArtistImages[0].ArtworkId));
        Assert.Equal("GizliSoz", Read(session.Lyrics, library.Current.Lyrics[0].TextId));
        MediaSamples.AssertContent(session, library.Current);
        var history = new ListeningHistory(session.Documents);
        await history.LoadAsync(Token);
        Assert.Equal(song.Id, Assert.Single(history.Events).SongId);
        Assert.Equal(ThemeMode.Light, (await session.Preferences.LoadAsync(Token)).Preferences.Theme);

        static string Read(IFileStore store, Guid id)
        {
            using var reader = new StreamReader(store.Open(id));
            return reader.ReadToEnd();
        }
    }

    private async Task AddListeningAsync(IAccountSession session, Guid song)
    {
        var history = new ListeningHistory(session.Documents);
        await history.LoadAsync(Token);
        await history.AddAsync(new ListeningEvent
        {
            Id = Guid.NewGuid(),
            SongId = song,
            StartedAt = _clock.Now,
            EndedAt = _clock.Now.AddMinutes(3),
            Listened = TimeSpan.FromMinutes(3),
            End = ListeningEnd.Finished,
            Song = new ListeningSnapshot { Title = "GizliSarki", Duration = TimeSpan.FromMinutes(3), Artist = new(Guid.NewGuid(), "GizliSanatci") },
        });
    }

    private async Task BackUpAsync(IAccountSession session) =>
        Assert.Equal(BackupError.None, (await _backups.CreateAsync(session, BackupPath, BackupPassword, null, Token)).Error);

    private async Task<IOpenedBackup> OpenBackupAsync()
    {
        var opened = await _backups.OpenAsync(BackupPath, BackupPassword, null, Token);
        Assert.Equal(BackupError.None, opened.Error);
        return opened.Value!;
    }

    private async Task<(IAccountSession Session, string RecoveryKey)> RestoreAsync(Computer computer, RestoredAccount request)
    {
        using var backup = await OpenBackupAsync();
        using var pending = await _backups.PrepareRestoreAsync(backup, request, computer.Accounts.NewFolder(null));
        var created = await computer.Accounts.CreateAsync(pending, null, Token);
        Assert.Equal(AccountError.None, created.Error);
        return (created.Value!, pending.RecoveryKey);
    }

    private async Task<LibraryService> LibraryOf(IAccountSession session)
    {
        var library = new LibraryService(session.Library, _clock, artwork: session.Artwork, lyrics: session.Lyrics);
        await library.LoadAsync(Token);
        Assert.Equal(LibraryState.Ready, library.State);
        return library;
    }

    private static void Rewrite(string source, string target, Action<List<(string Name, byte[] Content)>> change)
    {
        var parts = new List<(string Name, byte[] Content)>();
        using (var zip = ZipFile.OpenRead(source))
        {
            foreach (var entry in zip.Entries)
            {
                using var stream = entry.Open();
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                parts.Add((entry.FullName, memory.ToArray()));
            }
        }

        change(parts);
        File.Delete(target);
        using var output = ZipFile.Open(target, ZipArchiveMode.Create);
        foreach (var (name, content) in parts)
        {
            using var stream = output.CreateEntry(name, CompressionLevel.NoCompression).Open();
            stream.Write(content);
        }
    }

    private static void CopyFolder(string source, string target)
    {
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith(".lock", StringComparison.Ordinal)))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    /// <summary>Anlık görüntü klasörü dışındaki bütün dosyalar ve içerikleri.</summary>
    private static Dictionary<string, string> Snapshot(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
        .Where(file => !file.EndsWith(".lock", StringComparison.Ordinal) && !file.Contains("before-merge-", StringComparison.Ordinal))
        .ToDictionary(file => file, file => Convert.ToHexString(File.ReadAllBytes(file)));

    /// <summary>Ayrı veri klasörü ve güvenli deposu olan bir bilgisayar.</summary>
    private sealed class Computer
    {
        public Computer(string root, string name, TimeProvider clock)
        {
            Paths = new MulipDataPaths(Path.Combine(root, name));
            var vaults = new AccountVaults(new FakeSecureKeyStore(), new FakeBootIdentity(), clock);
            Accounts = new AccountService(new JsonAccountRegistry(Paths, vaults), vaults, new PlainAccounts(new FakeSecureKeyStore(), clock), clock);
        }

        public MulipDataPaths Paths { get; }

        public AccountService Accounts { get; }
    }

    private sealed class Recorder : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }

    private sealed class Callback(Action<double> action) : IProgress<double>
    {
        public void Report(double value) => action(value);
    }

    /// <summary>Diskte yer tutmadan büyük dosya üretir; her bloğu farklıdır.</summary>
    private sealed class PatternStream(long length) : Stream
    {
        private long _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => length;

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var size = (int)Math.Min(count, length - _position);
            if (size >= 8)
            {
                BinaryPrimitives.WriteInt64LittleEndian(buffer.AsSpan(offset), _position);
            }

            _position += size;
            return size;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
