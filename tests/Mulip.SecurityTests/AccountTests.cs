using System.Text;
using Mulip.Application.Accounts;
using Mulip.Application.Demo;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.PlainAccounts;
using Mulip.Infrastructure.Demo;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Workspaces;
using Mulip.Tests.Shared;

namespace Mulip.SecurityTests;

/// <summary>Hesap oluşturma, açma, kurtarma, oturum ve yalıtım; gerçek şifreli dosyalar üzerinde.</summary>
public sealed class AccountTests : IDisposable
{
    private const string Password = "ana parola 1";
    private const string Backup = "yedek parola 1";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new() { Now = DateTimeOffset.UtcNow };
    private readonly FakeSecureKeyStore _keys = new();
    private readonly FakeBootIdentity _boot = new();
    private readonly MulipDataPaths _paths;

    public AccountTests() => _paths = new MulipDataPaths(Path.Combine(_root, "MulipData"));

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Nothing_is_written_until_the_recovery_key_is_confirmed()
    {
        var accounts = await StartAsync();

        using var pending = (await accounts.PrepareAsync(Request("Ada"), null)).Value!;

        Assert.NotEmpty(pending.RecoveryKey);
        Assert.False(Directory.Exists(_paths.AccountsDirectory));
        Assert.Empty(accounts.Accounts);
    }

    [Theory]
    [InlineData(" ", Password, Backup, AccountError.NameRequired)]
    [InlineData("Ada", "kısa", Backup, AccountError.PasswordTooShort)]
    [InlineData("Ada", Password, "kısa", AccountError.PasswordTooShort)]
    public async Task Invalid_account_is_rejected(string name, string password, string backup, AccountError expected)
    {
        var result = await (await StartAsync()).PrepareAsync(new NewAccount(name, password, backup, ""), null);

        Assert.Equal(expected, result.Error);
    }

    [Fact]
    public async Task Account_opens_with_each_secret_and_keeps_its_data()
    {
        var accounts = await StartAsync();
        var (id, recoveryKey) = await CreateAsync(accounts, "Ada", async session =>
        {
            await (await LibraryOf(session)).AddAsync("İğde Çiçeği", "Şule");
            await session.Preferences.SaveAsync(new AppPreferences { Theme = ThemeMode.Light });
        });

        foreach (var credential in new Credential[]
        {
            new(CredentialKind.Password, Password),
            new(CredentialKind.BackupPassword, Backup),
            new(CredentialKind.RecoveryKey, recoveryKey.ToLowerInvariant()),
        })
        {
            accounts = await StartAsync();
            await using var session = await OpenAsync(accounts, id, credential);
            Assert.Equal("Ada", session.Profile.Name);
            Assert.Equal(["İğde Çiçeği"], (await LibraryOf(session)).Titles());
            Assert.Equal(ThemeMode.Light, (await session.Preferences.LoadAsync()).Preferences.Theme);
        }
    }

    [Fact]
    public async Task Wrong_secrets_are_rejected_and_change_nothing()
    {
        var accounts = await StartAsync();
        var (id, recoveryKey) = await CreateAsync(accounts, "Ada");
        var before = Snapshot(accounts.Accounts[0].Folder);

        Assert.Equal(AccountError.WrongCredential, await ErrorAsync(new(CredentialKind.Password, "yanlış parola")));
        Assert.Equal(AccountError.WrongCredential, await ErrorAsync(new(CredentialKind.Password, Backup)));
        Assert.Equal(AccountError.WrongCredential, await ErrorAsync(new(CredentialKind.BackupPassword, Password)));
        Assert.Equal(AccountError.RecoveryKeyMistyped, await ErrorAsync(new(CredentialKind.RecoveryKey, recoveryKey[..^1])));

        Assert.Equal(before, Snapshot(accounts.Accounts[0].Folder));

        async Task<AccountError> ErrorAsync(Credential credential) => (await accounts.OpenAsync(id, credential)).Error;
    }

    [Fact]
    public async Task No_user_content_or_secret_is_stored_in_plain_text()
    {
        var accounts = await StartAsync();
        var (_, recoveryKey) = await CreateAsync(accounts, "Görünen Ad", async session =>
        {
            var library = await LibraryOf(session);
            await library.AddAsync("COKGIZLISARKI", "GIZLISANATCI");
            await library.MoveToTrashAsync(await library.AddAsync("COPTEKISARKI"));
            await session.UpdateProfileAsync("Görünen Ad", "GIZLIACIKLAMA");
        });

        foreach (var file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories))
        {
            var text = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(file));
            foreach (var secret in new[]
            {
                "COKGIZLISARKI", "GIZLISANATCI", "COPTEKISARKI", "GIZLIACIKLAMA", Password, Backup,
                recoveryKey, recoveryKey.Replace("-", ""),
            })
            {
                Assert.False(text.Contains(secret, StringComparison.OrdinalIgnoreCase), $"{Path.GetFileName(file)}: {secret}");
            }
        }
    }

    [Theory]
    [InlineData(CredentialKind.Password)]
    [InlineData(CredentialKind.BackupPassword)]
    [InlineData(CredentialKind.RecoveryKey)]
    public async Task Main_password_can_be_changed_with_any_secret(CredentialKind proof)
    {
        var accounts = await StartAsync();
        var (id, recoveryKey) = await CreateAsync(accounts, "Ada", async session => await (await LibraryOf(session)).AddAsync("A"));
        var secret = proof switch
        {
            CredentialKind.Password => Password,
            CredentialKind.BackupPassword => Backup,
            _ => recoveryKey,
        };

        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            var dataBefore = Snapshot(session.Folder, "*.enc");
            Assert.Equal(AccountError.WrongCredential,
                await session.ChangePasswordAsync(CredentialKind.Password, new(proof, RightFormatWrongValue(proof)), "yeni parola 1"));
            Assert.Equal(AccountError.PasswordTooShort,
                await session.ChangePasswordAsync(CredentialKind.Password, new(proof, secret), "kısa"));
            Assert.Equal(AccountError.None,
                await session.ChangePasswordAsync(CredentialKind.Password, new(proof, secret), "yeni parola 1"));

            // Yalnız anahtar zarfı yenilenir; veri dosyaları yeniden şifrelenmez.
            Assert.Equal(dataBefore, Snapshot(session.Folder, "*.enc"));
        }

        Assert.Equal(AccountError.WrongCredential, (await accounts.OpenAsync(id, new(CredentialKind.Password, Password))).Error);
        foreach (var credential in new Credential[]
        {
            new(CredentialKind.Password, "yeni parola 1"),
            new(CredentialKind.BackupPassword, Backup),
            new(CredentialKind.RecoveryKey, recoveryKey),
        })
        {
            await using var session = await OpenAsync(accounts, id, credential);
            Assert.Equal(["A"], (await LibraryOf(session)).Titles());
        }
    }

    [Fact]
    public async Task Backup_password_changes_independently()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            Assert.Equal(AccountError.None, await session.ChangePasswordAsync(
                CredentialKind.BackupPassword, new(CredentialKind.Password, Password), "yeni yedek 1"));
        }

        Assert.Equal(AccountError.WrongCredential, (await accounts.OpenAsync(id, new(CredentialKind.BackupPassword, Backup))).Error);
        await (await OpenAsync(accounts, id, new(CredentialKind.BackupPassword, "yeni yedek 1"))).DisposeAsync();
        await (await OpenAsync(accounts, id, new(CredentialKind.Password, Password))).DisposeAsync();
    }

    [Fact]
    public async Task Old_recovery_key_works_until_the_new_one_is_activated()
    {
        var accounts = await StartAsync();
        var (id, oldKey) = await CreateAsync(accounts, "Ada");
        string newKey;
        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            Assert.Equal(AccountError.WrongCredential,
                (await session.PrepareRecoveryKeyAsync(new(CredentialKind.Password, "yanlış parola"))).Error);
            newKey = (await session.PrepareRecoveryKeyAsync(new(CredentialKind.Password, Password))).Value!.RecoveryKey;
        }

        Assert.Equal(AccountError.WrongCredential, (await accounts.OpenAsync(id, new(CredentialKind.RecoveryKey, newKey))).Error);
        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.RecoveryKey, oldKey)))
        {
            var pending = (await session.PrepareRecoveryKeyAsync(new(CredentialKind.Password, Password))).Value!;
            newKey = pending.RecoveryKey;
            Assert.Equal(AccountError.None, await session.ActivateRecoveryKeyAsync(pending));
        }

        Assert.Equal(AccountError.WrongCredential, (await accounts.OpenAsync(id, new(CredentialKind.RecoveryKey, oldKey))).Error);
        await (await OpenAsync(accounts, id, new(CredentialKind.RecoveryKey, newKey))).DisposeAsync();
    }

    [Fact]
    public async Task Session_continues_once_after_a_normal_exit()
    {
        await CreateAsync(await StartAsync(), "Ada", session =>
        {
            Assert.True(session.RememberForNextStart());
            return Task.CompletedTask;
        });

        await using (var resumed = await ResumeOnlyAccountAsync())
        {
            Assert.Equal("Ada", resumed!.Profile.Name);
        }

        // Belirteç tüketildi: uygulama bu kez çöktüyse sonraki açılışta parola gerekir.
        Assert.Null(await ResumeOnlyAccountAsync());
    }

    [Theory]
    [InlineData("açılış-2")]
    [InlineData(null)]
    public async Task Session_does_not_continue_after_a_restart(string? bootId)
    {
        await CreateAsync(await StartAsync(), "Ada", session =>
        {
            session.RememberForNextStart();
            return Task.CompletedTask;
        });
        _boot.Current = bootId;

        Assert.Null(await ResumeOnlyAccountAsync());
        Assert.DoesNotContain("session", _keys.Secrets.Keys);
    }

    /// <summary>"Beni hatırla" (1.1.2): yeniden başlatma, çökme ve hesaptan çıkış parola sordurmaz; sır her açılışta yerinde kalır.</summary>
    [Fact]
    public async Task Remembered_account_opens_without_password_after_a_restart_crash_and_sign_out()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        Assert.True(await accounts.SetPasswordRememberedAsync(session, remembers: true));
        await accounts.LockAsync(session);

        _boot.Current = "açılış-2";
        for (var i = 0; i < 2; i++)
        {
            // Hesap kapanırken belirteç bırakılmaz; bu, çöken uygulamaya karşılık gelir.
            await using var resumed = await ResumeOnlyAccountAsync();
            Assert.Equal("Ada", resumed!.Profile.Name);
        }

        Assert.True(Assert.Single((await StartAsync()).Accounts).RemembersPassword);
        Assert.DoesNotContain(_keys.Secrets.Values, secret => secret.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(Password)) >= 0);
    }

    [Fact]
    public async Task Lock_button_asks_for_the_password_once_and_keeps_the_choice()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var (otherId, _) = await CreateAsync(accounts, "Mert");
        foreach (var account in new[] { id, otherId })
        {
            await using var opened = await OpenAsync(accounts, account, new(CredentialKind.Password, Password));
            Assert.True(await accounts.SetPasswordRememberedAsync(opened, remembers: true));
            Assert.True(opened.RememberForNextStart());
        }

        Assert.True(await accounts.OpensWithoutPasswordAsync(accounts.Accounts.Single(entry => entry.Id == otherId)));
        Assert.True(await accounts.RequirePasswordAsync(otherId));

        // Hem hatırlanan sır hem bekleyen belirteç silinir; öteki hesap etkilenmez.
        var locked = accounts.Accounts.Single(entry => entry.Id == otherId);
        Assert.False(await accounts.OpensWithoutPasswordAsync(locked));
        Assert.True(locked.RemembersPassword);
        Assert.Null(await accounts.TryResumeAsync(otherId));
        await using var resumed = await accounts.TryResumeAsync(id);
        Assert.NotNull(resumed);
    }

    [Theory]
    [InlineData("kapatma")]
    [InlineData("parola")]
    [InlineData("cihaz")]
    [InlineData("silme")]
    [InlineData("listeden kaldırma")]
    public async Task Remembering_ends_when_the_account_changes(string change)
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        Assert.True(await accounts.SetPasswordRememberedAsync(session, remembers: true));
        Assert.Contains(_keys.Secrets.Keys, name => name.StartsWith("remember-", StringComparison.Ordinal));

        switch (change)
        {
            case "kapatma":
                Assert.True(await accounts.SetPasswordRememberedAsync(session, remembers: false));
                Assert.False(Assert.Single(accounts.Accounts).RemembersPassword);
                break;
            case "parola":
                Assert.Equal(AccountError.None, await session.ChangePasswordAsync(
                    CredentialKind.Password, new(CredentialKind.Password, Password), "yepyeni parola 1"));
                break;
            case "cihaz":
                Assert.Equal(AccountError.None, await session.RevokeDeviceAsync(session.CurrentDeviceId!.Value));
                break;
            case "silme":
                Assert.Equal(AccountError.None, (await accounts.DeleteAsync(session)).Error);
                break;
            default:
                Assert.Equal(AccountError.None, await accounts.RemoveFromListAsync(id));
                break;
        }

        await session.DisposeAsync();
        Assert.DoesNotContain(_keys.Secrets.Keys, name => name.StartsWith("remember-", StringComparison.Ordinal));
        Assert.Null(await accounts.TryResumeAsync(id));
    }

    /// <summary>Sır yalnız ait olduğu hesabı ve yalnız yetkili cihazda açar.</summary>
    [Fact]
    public async Task Remembered_secret_works_only_for_its_account_on_this_device()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var (otherId, _) = await CreateAsync(accounts, "Mert");
        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            Assert.True(await accounts.SetPasswordRememberedAsync(session, remembers: true));
        }

        _keys.Secrets[$"remember-{otherId:N}"] = _keys.Secrets[$"remember-{id:N}"];
        Assert.Null(await accounts.TryResumeAsync(otherId));

        // Cihaz anahtarı yoksa (ör. başka bilgisayara kopyalanan sır) parola gerekir.
        var device = _keys.Secrets[$"device-{id:N}"];
        _keys.Secrets.Remove($"device-{id:N}");
        Assert.Null(await accounts.TryResumeAsync(id));
        _keys.Secrets[$"device-{id:N}"] = device;
        await using (var resumed = await accounts.TryResumeAsync(id))
        {
            Assert.NotNull(resumed);
        }

        _keys.Secrets[$"remember-{id:N}"][^1] ^= 1;
        Assert.Null(await accounts.TryResumeAsync(id));
    }

    [Fact]
    public async Task Nothing_is_remembered_without_a_secure_store()
    {
        _keys.IsAvailable = false;
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            Assert.False(accounts.CanRememberPassword);
            Assert.False(await accounts.SetPasswordRememberedAsync(session, remembers: true));
        }

        Assert.Empty(_keys.Secrets);
        Assert.Null(await accounts.TryResumeAsync(id));
    }

    /// <summary>Çıkış düğmesi kilitlemez (1.1.2): anahtar yalnız bellekte kalır; kilitleme veya Mulip'in kapanması onu siler.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Signed_out_account_reopens_without_password_only_while_the_app_runs(bool hasSecureStore)
    {
        _keys.IsAvailable = hasSecureStore;
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        await accounts.SignOutAsync(await OpenAsync(accounts, id, new(CredentialKind.Password, Password)));
        Assert.DoesNotContain(_keys.Secrets.Keys, name => name == "session" || name.StartsWith("remember-", StringComparison.Ordinal));
        Assert.True(await accounts.OpensWithoutPasswordAsync(Assert.Single(accounts.Accounts)));

        // Uygulama yeniden başlarsa parola gerekir; açık kalan uygulamada gerekmez.
        Assert.Null(await ResumeOnlyAccountAsync());
        var resumed = await accounts.TryResumeAsync(id);
        Assert.Equal("Ada", resumed!.Profile.Name);

        await accounts.SignOutAsync(resumed);
        Assert.True(await accounts.RequirePasswordAsync(id));
        Assert.False(await accounts.OpensWithoutPasswordAsync(Assert.Single(accounts.Accounts)));
        Assert.Null(await accounts.TryResumeAsync(id));
    }

    [Fact]
    public async Task Signing_out_after_revoking_this_device_asks_for_the_password()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        Assert.Equal(AccountError.None, await session.RevokeDeviceAsync(session.CurrentDeviceId!.Value));
        await accounts.SignOutAsync(session);
        Assert.Null(await accounts.TryResumeAsync(id));
    }

    [Fact]
    public async Task Locking_discards_the_session()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        session.RememberForNextStart();

        await accounts.LockAsync(session);

        Assert.Null(await ResumeOnlyAccountAsync());
        await Assert.ThrowsAsync<IOException>(() => session.Preferences.SaveAsync(AppPreferences.Default));
    }

    [Fact]
    public async Task Revoked_device_cannot_continue_but_can_be_added_again_with_the_password()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada", session =>
        {
            session.RememberForNextStart();
            return Task.CompletedTask;
        });
        var ticket = _keys.Secrets["session"];
        Guid first;
        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            first = session.CurrentDeviceId!.Value;
            Assert.Equal(AccountError.None, await session.RevokeDeviceAsync(first));
            Assert.Null(session.CurrentDeviceId);
            Assert.False(session.RememberForNextStart());
        }

        _keys.Secrets["session"] = ticket;
        Assert.Null(await ResumeOnlyAccountAsync());

        await using var reopened = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        Assert.NotEqual(first, reopened.CurrentDeviceId);
        Assert.Equal(2, reopened.Devices.Count);
        Assert.NotNull(reopened.Devices.Single(device => device.Id == first).RevokedAt);
    }

    [Fact]
    public async Task Without_a_secure_store_nothing_is_remembered()
    {
        _keys.IsAvailable = false;
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");

        await using var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));

        Assert.Null(session.CurrentDeviceId);
        Assert.False(session.RememberForNextStart());
        Assert.Empty(_keys.Secrets);
    }

    [Fact]
    public async Task Accounts_are_isolated_from_each_other()
    {
        var accounts = await StartAsync();
        var (first, _) = await CreateAsync(accounts, "Birinci", async session => await (await LibraryOf(session)).AddAsync("Birincinin"));
        var (second, _) = await CreateAsync(accounts, "İkinci", async session => await (await LibraryOf(session)).AddAsync("İkincinin"));
        var firstFolder = accounts.Accounts.Single(account => account.Id == first).Folder;
        var secondFolder = accounts.Accounts.Single(account => account.Id == second).Folder;
        var before = Snapshot(firstFolder);

        await using (var session = await OpenAsync(accounts, second, new(CredentialKind.Password, Password)))
        {
            var library = await LibraryOf(session);
            Assert.Equal(["İkincinin"], library.Titles());
            await library.AddAsync("Yeni");
        }

        Assert.Equal(before, Snapshot(firstFolder));

        // Aynı parolayı kullansalar bile bir hesabın dosyası diğerinde açılmaz.
        File.Copy(Path.Combine(firstFolder, "manifest.json.enc"), Path.Combine(secondFolder, "manifest.json.enc"), overwrite: true);
        await using var repaired = await OpenAsync(accounts, second, new(CredentialKind.Password, Password));
        Assert.Equal(["Yeni", "İkincinin"], (await LibraryOf(repaired)).Titles().Order().Reverse());
        Assert.Contains(repaired.Inspector.TakeStartupFindings(), finding => finding.Problem == IntegrityProblem.DamagedManifest);
    }

    [Fact]
    public async Task Demo_never_touches_accounts_and_cannot_run_inside_one()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada", async session => await (await LibraryOf(session)).AddAsync("Gerçek"));
        var accountBefore = Snapshot(accounts.Accounts[0].Folder);
        var keysBefore = _keys.Secrets.Keys.Order().ToList();

        var demoWorkspace = new DemoWorkspace(_paths);
        var demoLibrary = new LibraryService(demoWorkspace.Library, _clock);
        var demo = new DemoWorkspaceService(demoWorkspace, demoLibrary, new DemoWorkspaceMarker(_paths, _clock), new EmbeddedDemoMedia(), _clock);
        await demo.OpenAsync();
        await demoLibrary.AddAsync("Demo şarkısı");
        await demo.ResetAsync();

        Assert.Equal(accountBefore, Snapshot(accounts.Accounts[0].Folder));
        Assert.Equal(keysBefore, _keys.Secrets.Keys.Order());
        Assert.Equal(AccountError.NotAnAccount, (await accounts.AddFolderAsync(_paths.DemoDirectory)).Error);

        await using var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        var library = await LibraryOf(session);
        var wrongDemo = new DemoWorkspaceService(session, library, new DemoWorkspaceMarker(_paths, _clock), new EmbeddedDemoMedia(), _clock);
        await Assert.ThrowsAsync<InvalidOperationException>(wrongDemo.ResetAsync);
        await Assert.ThrowsAsync<InvalidOperationException>(() => wrongDemo.OpenAsync());
        Assert.Equal(["Gerçek"], library.Titles());
    }

    [Fact]
    public async Task Moved_account_is_found_only_at_its_own_new_folder()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var (other, _) = await CreateAsync(accounts, "Başka");
        var entry = accounts.Accounts.Single(account => account.Id == id);
        var moved = Path.Combine(_root, "tasinan");
        Directory.Move(entry.Folder, moved);

        Assert.Equal(AccountError.FolderMissing, (await accounts.OpenAsync(id, new(CredentialKind.Password, Password))).Error);
        Assert.False(Directory.Exists(entry.Folder));
        Assert.Equal(AccountError.NotAnAccount, await accounts.RelocateAsync(id, _root));
        Assert.Equal(AccountError.DifferentAccount,
            await accounts.RelocateAsync(id, accounts.Accounts.Single(account => account.Id == other).Folder));
        Assert.Equal(AccountError.None, await accounts.RelocateAsync(id, moved));

        await (await OpenAsync(await StartAsync(), id, new(CredentialKind.Password, Password))).DisposeAsync();
    }

    [Fact]
    public async Task Account_can_be_removed_from_the_list_and_added_again()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var folder = accounts.Accounts[0].Folder;
        Assert.Equal(AccountError.AlreadyRegistered, (await accounts.AddFolderAsync(folder)).Error);

        Assert.Equal(AccountError.None, await accounts.RemoveFromListAsync(id));
        Assert.True(Directory.Exists(folder));
        Assert.Empty((accounts = await StartAsync()).Accounts);

        Assert.Equal((AccountError.None, id), await accounts.AddFolderAsync(folder));
        await (await OpenAsync(accounts, id, new(CredentialKind.Password, Password))).DisposeAsync();
        Assert.Equal("Ada", accounts.Accounts[0].Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ bozuk")]
    public async Task Lost_registry_is_rebuilt_from_the_account_folders(string? content)
    {
        var (id, _) = await CreateAsync(await StartAsync(), "Ada");
        if (content is null)
        {
            File.Delete(_paths.AccountRegistryFile);
        }
        else
        {
            await File.WriteAllTextAsync(_paths.AccountRegistryFile, content);
        }

        var accounts = await StartAsync();

        Assert.Equal(id, Assert.Single(accounts.Accounts).Id);
        Assert.Equal(content is null ? 0 : 1,
            Directory.GetFiles(Path.GetDirectoryName(_paths.AccountRegistryFile)!, "registry.corrupt-*.json").Length);
        await (await OpenAsync(accounts, id, new(CredentialKind.Password, Password))).DisposeAsync();
        Assert.Equal("Ada", accounts.Accounts[0].Name);
    }

    [Theory]
    [InlineData("header", "Recovery/header")]
    [InlineData("Recovery/header", "header")]
    public async Task Damaged_header_is_repaired_from_its_copy(string damaged, string copy)
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var folder = accounts.Accounts[0].Folder;
        await File.WriteAllTextAsync(Path.Combine(folder, damaged), "bozuk");

        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            Assert.Equal(IntegrityProblem.DamagedHeader, Assert.Single(session.Inspector.TakeStartupFindings()).Problem);
        }

        Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(folder, copy)), await File.ReadAllBytesAsync(Path.Combine(folder, damaged)));
    }

    [Fact]
    public async Task Old_password_is_not_accepted_through_a_stale_header_copy()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var copy = Path.Combine(accounts.Accounts[0].Folder, "Recovery", "header");
        var stale = await File.ReadAllBytesAsync(copy);
        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            await session.ChangePasswordAsync(CredentialKind.Password, new(CredentialKind.Password, Password), "yeni parola 1");
        }

        await File.WriteAllBytesAsync(copy, stale);

        Assert.Equal(AccountError.WrongCredential, (await accounts.OpenAsync(id, new(CredentialKind.Password, Password))).Error);
        await (await OpenAsync(accounts, id, new(CredentialKind.Password, "yeni parola 1"))).DisposeAsync();
        Assert.NotEqual(stale, await File.ReadAllBytesAsync(copy));
    }

    [Fact]
    public async Task Damaged_library_offers_the_previous_version_and_keeps_a_copy()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada", async session =>
        {
            var library = await LibraryOf(session);
            await library.AddAsync("Eski");
            await library.AddAsync("Yeni");
        });
        var folder = accounts.Accounts[0].Folder;
        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            Assert.Equal(["Yeni", "Eski"], (await LibraryOf(session)).Titles().Order().Reverse());
        }

        // Yeni sürümün şarkı dosyasını ve kopyasını boz.
        foreach (var file in Directory.GetFiles(folder, "songs.*.enc", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileName).MaxBy(group => File.GetLastWriteTimeUtc(group.First()))!)
        {
            await File.WriteAllTextAsync(file, "bozuk");
        }

        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            var library = await LibraryOf(session);
            Assert.Equal(LibraryState.Corrupt, library.State);
            Assert.Equal(LibraryError.NotReady, (await library.AddSongAsync(new SongDraft("X", "", "1:00"))).Error);

            Assert.True((await library.RestorePreviousVersionAsync()).Succeeded);
            Assert.Equal(["Eski"], library.Titles());
            Assert.DoesNotContain(await session.Inspector.InspectAllAsync(), finding => finding.NeedsAttention());
        }

        Assert.Contains(Directory.GetFiles(Path.Combine(folder, "Recovery"), "songs.*.enc", SearchOption.AllDirectories),
            file => file.Contains("damaged-"));
        await using var reopened = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        Assert.Equal(["Eski"], (await LibraryOf(reopened)).Titles());
    }

    [Fact]
    public async Task Integrity_checks_run_on_schedule_and_resolve_problems()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada", async session => await (await LibraryOf(session)).AddAsync("A"));
        await using var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        var library = new LibraryService(session.Library, _clock);
        var integrity = new IntegrityService(session, library, _clock);

        await integrity.StartAsync(await library.LoadAsync());
        Assert.Equal((1, _clock.Now), (integrity.History.Reports.Count, integrity.History.LastFullCheckAt));

        // Bir hafta dolmadan yeniden açmak yeni tam kontrol başlatmaz; dolunca başlatır.
        _clock.Now += TimeSpan.FromDays(6);
        await integrity.StartAsync(await library.LoadAsync());
        Assert.Single(integrity.History.Reports);
        _clock.Now += TimeSpan.FromDays(1);
        await integrity.StartAsync(await library.LoadAsync());
        Assert.Equal(IntegrityTrigger.Weekly, integrity.History.Reports[0].Trigger);

        var artists = Directory.GetFiles(session.Folder, "artists.*.enc", SearchOption.AllDirectories)
            .ToDictionary(file => file, File.ReadAllBytes);
        foreach (var file in artists.Keys)
        {
            await File.WriteAllTextAsync(file, "bozuk");
        }

        Assert.NotEmpty((await integrity.CheckAsync(IntegrityTrigger.User))!.Findings);
        Assert.NotEmpty(integrity.History.OpenProblems);

        foreach (var (file, content) in artists)
        {
            await File.WriteAllBytesAsync(file, content);
        }

        await integrity.CheckAsync(IntegrityTrigger.User);
        Assert.Empty(integrity.History.OpenProblems);
        Assert.Equal(4, integrity.History.Reports.Count);
        Assert.Equal(4, (await session.IntegrityHistory.LoadAsync()).Reports.Count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Account_from_older_library_version_is_upgraded_on_first_save(int version)
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada");
        var folder = accounts.Accounts[0].Folder;
        var header = AccountHeader.TryParse(await File.ReadAllBytesAsync(Path.Combine(folder, "header")))!;

        // Aşama 5'in (sürüm 1), 6'nın (2) veya 8'in (3) yazdığı hesabı canlandır.
        using (var key = header.TryUnlock(new(CredentialKind.Password, Password))!)
        {
            var old = Path.Combine(_root, "eski");
            Directory.CreateDirectory(old);
            File.Copy(Path.Combine(folder, "header"), Path.Combine(old, "header"));
            var now = _clock.Now;
            var song = new Song { Id = Guid.NewGuid(), Title = "Eski Şarkı", Duration = new(60), AddedAt = now, LastModifiedAt = now };
            var documents = new Dictionary<string, byte[]>
            {
                [VaultDocuments.Songs] = VaultDocument<IReadOnlyList<Song>>.Serialize([song], version),
                [VaultDocuments.Artists] = VaultDocument<IReadOnlyList<Artist>>.Serialize([Artist.Unknown], version),
                [VaultDocuments.SongArtists] = VaultDocument<IReadOnlyList<SongArtistRelation>>.Serialize(
                    [SongArtistRelation.CreatePrimary(song.Id, Artist.Unknown.Id, now)], version),
                [VaultDocuments.Trash] = VaultDocument<IReadOnlyList<TrashedSong>>.Serialize([], version),
                [VaultDocuments.Tombstones] = VaultDocument<IReadOnlyList<Tombstone>>.Serialize([], version),
                [VaultDocuments.Profile] = VaultDocument<AccountProfile>.Serialize(
                    new AccountProfile { Name = "Ada", CreatedAt = now, LastModifiedAt = now }),
            };
            if (version >= 2)
            {
                documents[VaultDocuments.Media] = VaultDocument<IReadOnlyList<MediaAsset>>.Serialize([], version);
                documents[VaultDocuments.Albums] = VaultDocument<IReadOnlyList<Album>>.Serialize([], version);
                documents[VaultDocuments.AlbumTracks] = VaultDocument<IReadOnlyList<AlbumTrack>>.Serialize([], version);
                documents[VaultDocuments.Genres] = VaultDocument<IReadOnlyList<Genre>>.Serialize([], version);
                documents[VaultDocuments.SongGenres] = VaultDocument<IReadOnlyList<SongGenre>>.Serialize([], version);
            }

            if (version == 3)
            {
                // Boş listelerin türü dosyada yazmaz.
                foreach (var name in VaultDocuments.Library.Where(name => VaultDocuments.IntroducedIn(name) == 3))
                {
                    documents[name] = VaultDocument<IReadOnlyList<string>>.Serialize([], version);
                }
            }

            await AccountVault.CreateAsync(old, id, key, documents, _clock);
            Directory.Delete(folder, recursive: true);
            Directory.Move(old, folder);
        }

        await using (var session = await OpenAsync(accounts, id, new(CredentialKind.Password, Password)))
        {
            var library = await LibraryOf(session);
            Assert.Equal(["Eski Şarkı"], library.Titles());
            Assert.False(Directory.Exists(Path.Combine(folder, "Recovery", $"version{version}")));
            await library.AddAsync("Yeni Şarkı");
            Assert.Equal(version switch { 1 => 6, 2 => 11, _ => 21 }, Directory.GetFiles(Path.Combine(folder, "Recovery", $"version{version}")).Length);
            Assert.Empty(await session.Inspector.InspectAllAsync());
            // Müzik eklenmeyen hesap eski biçimde kalır; Mulip 1.0 onu açabilir.
            Assert.True(session.Media.ChangesAccountFormat);
        }

        await using var reopened = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        Assert.Equal(["Eski Şarkı", "Yeni Şarkı"], (await LibraryOf(reopened)).Titles().Order());
    }

    [Fact]
    public async Task Replaced_history_and_index_files_are_cleaned_up()
    {
        var accounts = await StartAsync();
        var (id, _) = await CreateAsync(accounts, "Ada", async session =>
        {
            var library = await LibraryOf(session);
            for (var i = 0; i < 3; i++)
            {
                await session.Documents.SaveAsync("history-2026-12", new OperationBook([]));
                await session.Documents.SaveAsync(DocumentNames.SearchIndex, new OperationBook([]));
                await library.AddAsync($"Şarkı {i}");
            }

            Assert.Empty(await session.Inspector.InspectAllAsync());
        });

        await using var reopened = await OpenAsync(accounts, id, new(CredentialKind.Password, Password));
        Assert.Empty(await reopened.Inspector.InspectAllAsync());
    }

    private static NewAccount Request(string name) => new(name, Password, Backup, "");

    private static string RightFormatWrongValue(CredentialKind kind) => kind == CredentialKind.RecoveryKey
        ? RecoveryKey.Format(new byte[32])
        : "yanlış parola";

    /// <summary>Uygulamanın baştan açılmasına karşılık gelir.</summary>
    /// <summary>Yeniden başlat ve listedeki tek hesabı belirteçle açmayı dene; açılışta liste her zaman gösterilir (Aşama 13).</summary>
    private async Task<IAccountSession?> ResumeOnlyAccountAsync()
    {
        var accounts = await StartAsync();
        return await accounts.TryResumeAsync(Assert.Single(accounts.Accounts).Id);
    }

    private async Task<AccountService> StartAsync()
    {
        var vaults = new AccountVaults(_keys, _boot, _clock);
        var accounts = new AccountService(new JsonAccountRegistry(_paths, vaults), vaults, new PlainAccounts(_keys, _clock), _clock);
        await accounts.LoadAsync();
        return accounts;
    }

    private static async Task<(Guid Id, string RecoveryKey)> CreateAsync(
        AccountService accounts, string name, Func<IAccountSession, Task>? use = null)
    {
        using var pending = (await accounts.PrepareAsync(Request(name), null)).Value!;
        var created = await accounts.CreateAsync(pending);
        Assert.Equal(AccountError.None, created.Error);
        await using var session = created.Value!;
        if (use is not null)
        {
            await use(session);
        }

        return (session.Id, pending.RecoveryKey);
    }

    private static async Task<IAccountSession> OpenAsync(AccountService accounts, Guid id, Credential credential)
    {
        var result = await accounts.OpenAsync(id, credential);
        Assert.Equal(AccountError.None, result.Error);
        return result.Value!;
    }

    private async Task<LibraryService> LibraryOf(IAccountSession session)
    {
        var library = new LibraryService(session.Library, _clock);
        await library.LoadAsync();
        return library;
    }

    private static Dictionary<string, string> Snapshot(string folder, string pattern = "*") =>
        Directory.GetFiles(folder, pattern, SearchOption.AllDirectories)
            .Where(file => !file.EndsWith(".lock"))
            .ToDictionary(file => file, file => Convert.ToHexString(File.ReadAllBytes(file)));
}
