using System.Text;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Security;
using Mulip.Tests.Shared;

namespace Mulip.SecurityTests;

/// <summary>Şifreli kasanın çökme, bozulma ve kaybolma karşısındaki davranışı.</summary>
public sealed class VaultTests : IAsyncLifetime
{
    private static readonly string[] CommitSteps =
    [
        "journal", "file:songs", "mirror:songs", "file:trash", "mirror:trash",
        "previous-manifest", "manifest", "manifest-mirror",
    ];

    private readonly string _folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly Guid _accountId = Guid.NewGuid();
    private readonly MasterKey _key = MasterKey.Generate();
    private readonly ManualClock _clock = new() { Now = DateTimeOffset.UtcNow };

    public static TheoryData<string> Steps => [.. CommitSteps];

    public async ValueTask InitializeAsync()
    {
        // Kasa, başlığı olan klasörü hesap sayar; içeriği bu testler için önemsizdir.
        await File.WriteAllTextAsync(Path.Combine(_folder, AccountVault.HeaderFile), "başlık");
        await AccountVault.CreateAsync(_folder, _accountId, _key, Documents("şarkı-1", "çöp-1", "ayar-1"), _clock);
    }

    public ValueTask DisposeAsync()
    {
        _key.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }

        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Committed_documents_are_read_back_after_reopening()
    {
        using (var vault = await OpenAsync())
        {
            await vault.CommitAsync(Library("şarkı-2", "çöp-2"));
            await vault.CommitAsync(Library("şarkı-3", "çöp-3"));
        }

        using var reopened = await OpenAsync();
        Assert.Equal(("şarkı-3", "çöp-3", "ayar-1"), await ReadAllAsync(reopened));
        Assert.Equal("şarkı-2", Text(await reopened.ReadPreviousAsync(VaultDocuments.Songs)));
        Assert.Empty(reopened.TakeStartupFindings());
        Assert.Empty(await reopened.VerifyAllAsync());
        Assert.Null(await reopened.ReadAsync("yok"));
    }

    /// <summary>Yeni ayın klasörü daha oluşmamışken çökme, hesabın açılmasını engellemez.</summary>
    [Fact]
    public async Task Crash_before_the_first_file_of_a_new_folder_is_recovered()
    {
        using (var vault = await OpenAsync())
        {
            vault.StepReached = step => throw (step == "journal" ? new SimulatedCrashException() : new InvalidOperationException(step));
            await Assert.ThrowsAsync<SimulatedCrashException>(
                () => vault.CommitAsync(new Dictionary<string, byte[]> { ["history-2027-01"] = Encoding.UTF8.GetBytes("geçmiş") }));
        }

        Assert.False(Directory.Exists(Path.Combine(_folder, "History")));
        using var reopened = await OpenAsync();
        Assert.Equal(("şarkı-1", "çöp-1", "ayar-1"), await ReadAllAsync(reopened));
    }

    /// <summary>Eski sürümlerin biriktirdiği dosyalar temizlenir; başka hiçbir tanınmayan dosyaya dokunulmaz.</summary>
    [Fact]
    public async Task Full_check_removes_only_replaced_history_files()
    {
        using var vault = await OpenAsync();
        await vault.CommitAsync(new Dictionary<string, byte[]> { ["history-2026-12"] = Encoding.UTF8.GetBytes("yeni") });
        var replaced = Write("history-2026-12", _key, TimeSpan.FromDays(-1));
        var newer = Write("history-2026-12", _key, TimeSpan.FromDays(1));
        using var otherKey = MasterKey.Generate();
        var foreign = Write("history-2026-12", otherKey, TimeSpan.FromDays(-1));
        var otherMonth = Write("history-2026-11", _key, TimeSpan.FromDays(-1));

        var findings = await vault.VerifyAllAsync();

        Assert.Equal(3, findings.Count);
        Assert.All(findings, finding => Assert.Equal(IntegrityProblem.UnknownFile, finding.Problem));
        Assert.Equal([false, true, true, true], new[] { replaced, newer, foreign, otherMonth }.Select(File.Exists));
        Assert.Equal("yeni", Text(await vault.ReadAsync("history-2026-12")));

        string Write(string name, MasterKey key, TimeSpan age)
        {
            var id = Guid.NewGuid();
            var path = Path.Combine(_folder, "History", "2026", "12", $"{name}.{id:N}.json.enc");
            File.WriteAllBytes(path, EncryptedBlob.Encrypt(key, _accountId, name, id, "eski"u8));
            File.SetLastWriteTimeUtc(path, (_clock.Now + age).UtcDateTime);
            return path;
        }
    }

    [Theory]
    [MemberData(nameof(Steps))]
    public async Task Crash_at_any_step_leaves_one_complete_state(string step)
    {
        using (var vault = await OpenAsync())
        {
            await vault.CommitAsync(Library("şarkı-2", "çöp-2"));
            vault.StepReached = reached =>
            {
                if (reached == step)
                {
                    throw new SimulatedCrashException();
                }
            };
            await Assert.ThrowsAsync<SimulatedCrashException>(() => vault.CommitAsync(Library("şarkı-3", "çöp-3")));
        }

        using var reopened = await OpenAsync();

        // Manifest yazıldıysa yeni, yazılmadıysa eski durum; ikisinin karışımı asla görünmez.
        var isCommitted = step is "manifest" or "manifest-mirror";
        Assert.Equal(isCommitted ? ("şarkı-3", "çöp-3", "ayar-1") : ("şarkı-2", "çöp-2", "ayar-1"), await ReadAllAsync(reopened));
        Assert.Equal([new IntegrityFinding(IntegrityProblem.InterruptedOperation, IntegrityAction.RolledBack, Path.Combine("Operations", "journal.json"))],
            reopened.TakeStartupFindings());
        Assert.Empty(await reopened.VerifyAllAsync());

        await reopened.CommitAsync(Library("şarkı-4", "çöp-4"));
        Assert.Equal(("şarkı-4", "çöp-4", "ayar-1"), await ReadAllAsync(reopened));
        Assert.Empty(await reopened.VerifyAllAsync());
    }

    [Fact]
    public async Task Crash_while_writing_a_temporary_file_is_cleaned_up()
    {
        using (var vault = await OpenAsync())
        {
            vault.StepReached = _ => throw new SimulatedCrashException();
            await Assert.ThrowsAsync<SimulatedCrashException>(() => vault.CommitAsync(Library("x", "y")));
        }

        var leftover = Path.Combine(_folder, "Data", $"songs.json.enc.{Guid.NewGuid():N}.tmp");
        var foreign = Path.Combine(_folder, "Data", "kullanicinin.tmp");
        await File.WriteAllTextAsync(leftover, "yarım", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(foreign, "dokunma", TestContext.Current.CancellationToken);

        using var reopened = await OpenAsync();

        Assert.False(File.Exists(leftover));
        Assert.True(File.Exists(foreign));
        Assert.Equal([new IntegrityFinding(IntegrityProblem.UnknownFile, IntegrityAction.LeftUntouched, Path.Combine("Data", "kullanicinin.tmp"))],
            await reopened.VerifyAllAsync());
    }

    [Fact]
    public async Task Failed_write_keeps_the_previous_state_and_vault_stays_usable()
    {
        using var vault = await OpenAsync();
        vault.StepReached = step =>
        {
            if (step == "file:trash")
            {
                throw new IOException("disk dolu");
            }
        };
        await Assert.ThrowsAsync<IOException>(() => vault.CommitAsync(Library("şarkı-2", "çöp-2")));
        Assert.Equal(("şarkı-1", "çöp-1", "ayar-1"), await ReadAllAsync(vault));
        Assert.Empty(await vault.VerifyAllAsync());

        vault.StepReached = null;
        await vault.CommitAsync(Library("şarkı-2", "çöp-2"));
        Assert.Equal(("şarkı-2", "çöp-2", "ayar-1"), await ReadAllAsync(vault));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task One_damaged_or_missing_copy_is_repaired_from_the_other(bool damageMirror, bool delete)
    {
        var path = FileOf("songs", mirror: damageMirror);
        Damage(path, delete);

        using var vault = await OpenAsync();
        var findings = await vault.VerifyAllAsync();

        var finding = Assert.Single(findings);
        Assert.Equal(
            (delete ? IntegrityProblem.MissingFile : IntegrityProblem.DamagedFile, IntegrityAction.RestoredFromCopy, Path.GetRelativePath(_folder, path)),
            (finding.Problem, finding.Action, finding.Subject));
        Assert.Equal("şarkı-1", Text(await vault.ReadAsync(VaultDocuments.Songs)));
        Assert.Empty(await vault.VerifyAllAsync());
    }

    [Fact]
    public async Task When_both_copies_are_damaged_nothing_is_guessed()
    {
        Damage(FileOf("songs", mirror: false));
        Damage(FileOf("songs", mirror: true));
        var before = await File.ReadAllBytesAsync(FileOf("songs", mirror: false), TestContext.Current.CancellationToken);

        using var vault = await OpenAsync();

        await Assert.ThrowsAsync<VaultDamagedException>(() => vault.ReadAsync(VaultDocuments.Songs));
        Assert.True(Assert.Single(await vault.VerifyAllAsync()).NeedsAttention());
        Assert.Equal(before, await File.ReadAllBytesAsync(FileOf("songs", mirror: false), TestContext.Current.CancellationToken));
        Assert.Equal("çöp-1", Text(await vault.ReadAsync(VaultDocuments.Trash)));
    }

    [Fact]
    public async Task Swapped_files_are_detected()
    {
        var songs = FileOf("songs", mirror: false);
        File.Copy(FileOf("trash", mirror: false), songs, overwrite: true);

        using var vault = await OpenAsync();

        Assert.Equal("şarkı-1", Text(await vault.ReadAsync(VaultDocuments.Songs)));
        Assert.Equal(IntegrityProblem.DamagedFile, Assert.Single(vault.TakeStartupFindings()).Problem);
    }

    [Theory]
    [InlineData("manifest.json.enc")]
    [InlineData("Recovery/manifest.json.enc")]
    public async Task Damaged_manifest_is_restored_from_its_copy(string manifest)
    {
        Damage(Path.Combine(_folder, manifest));

        using var vault = await OpenAsync();

        Assert.Equal(("şarkı-1", "çöp-1", "ayar-1"), await ReadAllAsync(vault));
        Assert.Equal((IntegrityProblem.DamagedManifest, IntegrityAction.RestoredFromCopy),
            vault.TakeStartupFindings().Select(finding => (finding.Problem, finding.Action)).Single());
        Assert.Empty(await vault.VerifyAllAsync());
    }

    [Fact]
    public async Task Previous_manifest_is_used_when_both_current_copies_are_damaged()
    {
        using (var vault = await OpenAsync())
        {
            await vault.CommitAsync(Library("şarkı-2", "çöp-2"));
        }

        Damage(Path.Combine(_folder, "manifest.json.enc"));
        Damage(Path.Combine(_folder, "Recovery", "manifest.json.enc"));

        using var reopened = await OpenAsync();

        Assert.Equal(("şarkı-1", "çöp-1", "ayar-1"), await ReadAllAsync(reopened));
        Assert.Equal(IntegrityAction.UsedPreviousVersion, Assert.Single(reopened.TakeStartupFindings()).Action);
        Assert.Single(Directory.GetDirectories(Path.Combine(_folder, "Recovery"), "damaged-*"));
    }

    [Fact]
    public async Task Vault_without_any_readable_manifest_is_left_untouched()
    {
        Damage(Path.Combine(_folder, "manifest.json.enc"));
        Damage(Path.Combine(_folder, "Recovery", "manifest.json.enc"));
        var before = Snapshot();

        await Assert.ThrowsAsync<VaultDamagedException>(OpenAsync);

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Changing_settings_does_not_replace_the_previous_library()
    {
        using var vault = await OpenAsync();
        await vault.CommitAsync(Library("şarkı-2", "çöp-2"));
        for (var index = 0; index < 5; index++)
        {
            await vault.CommitAsync(new Dictionary<string, byte[]> { [VaultDocuments.Settings] = Bytes($"ayar-{index}") });
        }

        Assert.Equal("şarkı-1", Text(await vault.ReadPreviousAsync(VaultDocuments.Songs)));
        Assert.Empty(await vault.VerifyAllAsync());
    }

    [Fact]
    public async Task Same_account_cannot_be_open_twice()
    {
        using (await OpenAsync())
        {
            await Assert.ThrowsAsync<VaultAlreadyOpenException>(OpenAsync);
        }

        (await OpenAsync()).Dispose();
    }

    [Fact]
    public async Task Change_made_by_another_program_is_not_overwritten()
    {
        using var vault = await OpenAsync();
        var manifest = Path.Combine(_folder, "manifest.json.enc");
        var old = await File.ReadAllBytesAsync(manifest, TestContext.Current.CancellationToken);
        await vault.CommitAsync(Library("şarkı-2", "çöp-2"));
        await File.WriteAllBytesAsync(manifest, old, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<LibraryChangedOutsideException>(() => vault.CommitAsync(Library("şarkı-3", "çöp-3")));
    }

    [Fact]
    public async Task Lost_folder_stops_writing_and_is_not_recreated()
    {
        using var vault = await OpenAsync();
        var lostCount = 0;
        vault.StorageLost += (_, _) => lostCount++;
        var moved = _folder + "-cikarildi";
        foreach (var file in Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith(".lock")))
        {
            var target = Path.Combine(moved, Path.GetRelativePath(_folder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(file, target);
        }

        try
        {
            await Assert.ThrowsAsync<IOException>(() => vault.CommitAsync(Library("şarkı-2", "çöp-2")));

            Assert.Equal(1, lostCount);
            Assert.DoesNotContain(Directory.GetFiles(_folder, "*", SearchOption.AllDirectories), file => !file.EndsWith(".lock"));
        }
        finally
        {
            Directory.Delete(moved, recursive: true);
        }
    }

    [Fact]
    public async Task Closed_vault_refuses_access()
    {
        var vault = await OpenAsync();
        await vault.CloseAsync();

        await Assert.ThrowsAsync<IOException>(() => vault.ReadAsync(VaultDocuments.Songs));
        await Assert.ThrowsAsync<IOException>(() => vault.CommitAsync(Library("x", "y")));
    }

    private static Dictionary<string, byte[]> Library(string songs, string trash) =>
        new() { [VaultDocuments.Songs] = Bytes(songs), [VaultDocuments.Trash] = Bytes(trash) };

    private static Dictionary<string, byte[]> Documents(string songs, string trash, string settings) =>
        new(Library(songs, trash)) { [VaultDocuments.Settings] = Bytes(settings) };

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static string Text(byte[]? content) => Encoding.UTF8.GetString(content!);

    private static async Task<(string Songs, string Trash, string Settings)> ReadAllAsync(AccountVault vault) =>
        (Text(await vault.ReadAsync(VaultDocuments.Songs)),
         Text(await vault.ReadAsync(VaultDocuments.Trash)),
         Text(await vault.ReadAsync(VaultDocuments.Settings)));

    private static void Damage(string path, bool delete = false)
    {
        if (delete)
        {
            File.Delete(path);
            return;
        }

        var content = File.ReadAllBytes(path);
        content[content.Length / 2] ^= 1;
        File.WriteAllBytes(path, content);
    }

    private string FileOf(string name, bool mirror) => Assert.Single(
        Directory.GetFiles(_folder, $"{name}.*.json.enc", SearchOption.AllDirectories),
        file => file.Contains($"{Path.DirectorySeparatorChar}Recovery{Path.DirectorySeparatorChar}") == mirror);

    private Dictionary<string, string> Snapshot() => Directory.GetFiles(_folder, "*", SearchOption.AllDirectories)
        .ToDictionary(file => file, file => Convert.ToHexString(File.ReadAllBytes(file)));

    private Task<AccountVault> OpenAsync() => AccountVault.OpenAsync(_folder, _accountId, _key, _clock);

    private sealed class SimulatedCrashException : Exception;
}
