using Mulip.Application.Diagnostics;
using Mulip.Application.Import;

namespace Mulip.Application.Accounts;

/// <summary>Hesap listesini yönetir; hesapları oluşturur, açar ve normal kapanıştan sonra sürdürür.</summary>
public sealed class AccountService(IAccountRegistry registry, IAccountVaults vaults, IPlainAccounts plain, TimeProvider clock)
{
    /// <summary>Silinmesi bitmemiş klasörler; kayıt defterinde tutulur, yarıda kalan silme açılışta tamamlanır.</summary>
    private IReadOnlyList<FolderToRemove> _foldersToRemove = [];

    /// <summary>Son açılan hesap baştadır.</summary>
    public IReadOnlyList<AccountEntry> Accounts { get; private set; } = [];

    /// <summary>Kayıt defteri okunamadıysa liste eksik olabilir ve üzerine yazılmaz.</summary>
    public bool IsRegistryAvailable { get; private set; } = true;

    /// <summary>
    /// Hesap listesini (kayıt defterini) okur, ardından önceki açılışta yarıda kalmış klasör silme işlerini tamamlar.
    /// Liste okunamazsa hata kaydedilir ve hesap işlemleri güvenli biçimde kapalı kalır.
    /// </summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var list = await registry.LoadAsync(cancellationToken);
            SetAccounts(list.Accounts);
            _foldersToRemove = list.FoldersToRemove;
            IsRegistryAvailable = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account-registry", exception);
            IsRegistryAvailable = false;
            return;
        }

        await FinishRemovalsAsync();
    }

    /// <summary>Hesap klasörü şu an erişilebilir mi? Örnek: harici disk takılı değilse false; hesap boş kütüphane gibi açılmaz.</summary>
    public static bool IsFolderAvailable(AccountEntry account) => Directory.Exists(account.Folder);

    /// <summary>Alanları doğrular ve anahtarları üretir. Diske bir şey yazmaz.</summary>
    public async Task<AccountResult<IPendingAccount>> PrepareAsync(NewAccount account, string? parentFolder)
    {
        var error = string.IsNullOrWhiteSpace(account.Name) ? AccountError.NameRequired : PasswordPolicy.Check(account.Password);
        if (error == AccountError.None)
        {
            error = PasswordPolicy.Check(account.BackupPassword);
        }

        return error == AccountError.None
            ? AccountResult<IPendingAccount>.Ok(await vaults.PrepareAsync(
                account with { Folder = registry.FolderForNewAccount(parentFolder) }))
            : AccountResult<IPendingAccount>.Fail(error);
    }

    /// <summary>Yedekten kurulacak hesabın klasörü.</summary>
    public string NewFolder(string? parentFolder) => registry.FolderForNewAccount(parentFolder);

    /// <param name="progress">Yedekten kurulurken 0 ile 1 arası.</param>
    public async Task<AccountResult<IAccountSession>> CreateAsync(
        IPendingAccount pending, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        // Yedekten kurulum onlarca GB yazabilir. Yarım klasörün yeri önce kaydedilir; çökerse sonraki açılışta silinir.
        var draft = new FolderToRemove(pending.Id, DraftOf(pending.Folder));
        if (await SaveAsync(Accounts, [.. _foldersToRemove, draft]) is var error and not AccountError.None)
        {
            return AccountResult<IAccountSession>.Fail(error);
        }

        var created = await vaults.CreateAsync(pending, progress, cancellationToken);
        if (created.Value is { } session)
        {
            vaults.ForgetSession();
            await RememberAsync(session);
            await SaveAsync(Accounts, [.. _foldersToRemove.Where(item => item != draft)]);
        }
        else
        {
            await RemoveFoldersAsync([draft]);
        }

        return created;
    }

    /// <summary>Hesap, adı değiştirilmeden önce bu yan klasörde hazırlanır.</summary>
    public static string DraftOf(string folder) => $"{folder}.creating-copy";

    /// <summary>Şifresiz hesabı alanlarını sınayıp kurar ve açar (Belge 01 §3.1, Aşama 13).</summary>
    /// <param name="parentFolder">Boşsa uygulamanın veri klasörü.</param>
    public async Task<AccountResult<IPlainAccount>> CreatePlainAsync(NewPlainAccount account, string? parentFolder)
    {
        var error = string.IsNullOrWhiteSpace(account.Name) ? AccountError.NameRequired : account.Lock.Check();
        if (error != AccountError.None)
        {
            return AccountResult<IPlainAccount>.Fail(error);
        }

        var created = await plain.CreateAsync(account with { Name = account.Name.Trim() }, registry.FolderForNewAccount(parentFolder));
        if (created.Value is { } opened)
        {
            vaults.ForgetSession();
            await RememberAsync(opened);
        }

        return created;
    }

    /// <summary>
    /// Şifresiz yedeği yeni klasöre hesap olarak kurar. Klasör ve taslağı önce silinecekler listesine yazılır: kurulum
    /// yarıda kalırsa yarım klasör sonraki açılışta silinir. Tamamlanmış hesap (içinde <c>account.json</c> olan) bu yolla
    /// hiçbir zaman silinmez.
    /// </summary>
    /// <param name="restore">Verilen klasöre kurar ve açar.</param>
    public async Task<AccountResult<IPlainAccount>> RestorePlainAsync(
        string? parentFolder, Func<string, Task<AccountResult<IPlainAccount>>> restore)
    {
        var path = registry.FolderForNewAccount(parentFolder);
        FolderToRemove[] drafts = [new(Guid.Empty, $"{path}.creating-copy", IsEncrypted: false), new(Guid.Empty, path, IsEncrypted: false)];
        if (await SaveAsync(Accounts, [.. _foldersToRemove, .. drafts]) is var error and not AccountError.None)
        {
            return AccountResult<IPlainAccount>.Fail(error);
        }

        var restored = await restore(path);
        if (restored.Value is { } account)
        {
            vaults.ForgetSession();
            await RememberAsync(account);
            await SaveAsync(Accounts, [.. _foldersToRemove.Except(drafts)]);
        }
        else
        {
            await RemoveFoldersAsync(drafts);
        }

        return restored;
    }

    /// <summary>Listedeki şifresiz hesabın açılmadan okunabilen bilgisi (ad, parola var mı, güvenlik sorusu).</summary>
    public async Task<(AccountError Error, PlainAccountCard? Card)> ReadPlainAsync(Guid accountId)
    {
        if (Accounts.FirstOrDefault(entry => entry.Id == accountId) is not { IsEncrypted: false } account)
        {
            return (AccountError.NotAnAccount, null);
        }

        var (error, card) = await plain.ReadCardAsync(account.Folder);
        return error == AccountError.None && card!.Id != accountId ? (AccountError.DifferentAccount, null) : (error, card);
    }

    /// <summary>
    /// Hesap listesinde gösterilecek profil fotoğrafı. Şifreli hesabın fotoğrafı da şifrelidir ve hesap açılmadan okunamaz;
    /// kopyası dışarıda tutulmaz.
    /// </summary>
    public async Task<(IFileStore Store, Guid Id)?> FindPhotoAsync(AccountEntry account)
    {
        if (account.IsEncrypted || !IsFolderAvailable(account))
        {
            return null;
        }

        var (_, card) = await plain.ReadCardAsync(account.Folder);
        return card is { PhotoId: { } photo } && card.Id == account.Id ? (plain.ArtworkOf(account.Folder), photo) : null;
    }

    /// <summary>Listedeki şifresiz hesabı açar; parolasız hesapta <paramref name="password"/> boştur.</summary>
    public async Task<AccountResult<IPlainAccount>> OpenPlainAsync(Guid accountId, string? password)
    {
        if (Accounts.FirstOrDefault(entry => entry.Id == accountId) is not { IsEncrypted: false } account)
        {
            return AccountResult<IPlainAccount>.Fail(AccountError.NotAnAccount);
        }

        var opened = await plain.OpenAsync(accountId, account.Folder, password);
        if (opened.Value is { } session)
        {
            plain.ForgetUnlocked(accountId);
            vaults.ForgetSession();
            await RememberAsync(session);
        }

        return opened;
    }

    /// <summary>Unutulan parolayı güvenlik sorusunun cevabıyla değiştirir; yeni parola boşsa parola kaldırılır.</summary>
    public async Task<AccountError> ResetPlainPasswordAsync(Guid accountId, string answer, string? newPassword)
    {
        if (!string.IsNullOrEmpty(newPassword) && PasswordPolicy.Check(newPassword) is var policy and not AccountError.None)
        {
            return policy;
        }

        return Accounts.FirstOrDefault(entry => entry.Id == accountId) is { IsEncrypted: false } account
            ? await plain.ResetPasswordAsync(accountId, account.Folder, answer, newPassword)
            : AccountError.NotAnAccount;
    }

    /// <summary>Listedeki hesabı verilen sırla açar ve son açılan hesap olarak hatırlar.</summary>
    public async Task<AccountResult<IAccountSession>> OpenAsync(Guid accountId, Credential credential)
    {
        if (Accounts.FirstOrDefault(entry => entry.Id == accountId) is not { IsEncrypted: true } account)
        {
            return AccountResult<IAccountSession>.Fail(AccountError.NotAnAccount);
        }

        var opened = await vaults.OpenAsync(accountId, account.Folder, credential);
        if (opened.Value is { } session)
        {
            vaults.ForgetSession();
            await RememberAsync(session);
        }

        return opened;
    }

    /// <summary>
    /// Hesaptan kilitlemeden çıkıldıysa, hesap hatırlanıyorsa veya uygulama normal kapatılmışsa seçilen şifreli hesabı parola sormadan açar. Belirteç tek kullanımlıktır; başka bir
    /// hesabınsa harcanır ve o hesap da parola ister.
    /// </summary>
    public async Task<IAccountSession?> TryResumeAsync(Guid accountId)
    {
        if (Accounts.FirstOrDefault(entry => entry.Id == accountId && entry.IsEncrypted) is not { } account)
        {
            return null;
        }

        var session = await vaults.OpenUnlockedAsync(accountId, account.Folder)
            ?? await vaults.OpenRememberedAsync(accountId, account.Folder)
            ?? await vaults.TryResumeAsync(id => id == accountId ? account.Folder : null);
        if (session is not null)
        {
            vaults.ForgetSession();
            await RememberAsync(session);
        }

        return session;
    }

    /// <summary>Hatırlanan parolalı şifresiz hesabı açar; hatırlanmıyorsa veya açılamıyorsa <c>null</c> ve parola gerekir.</summary>
    public async Task<IPlainAccount?> TryResumePlainAsync(Guid accountId)
    {
        if (Accounts.FirstOrDefault(entry => entry.Id == accountId) is not { IsEncrypted: false } account)
        {
            return null;
        }

        var session = (await plain.OpenRememberedAsync(accountId, account.Folder)).Value;
        if (session is not null)
        {
            vaults.ForgetSession();
            await RememberAsync(session);
        }

        return session;
    }

    /// <summary>"Beni hatırla" sunulabilir mi? İşletim sisteminin güvenli deposu yoksa sunulmaz.</summary>
    public bool CanRememberPassword => vaults.CanRemember;

    /// <summary>
    /// "Beni hatırla" seçimini uygular (Belge 03 §7, 1.1.2): seçilirse hesap bu bilgisayarda, uygulama veya bilgisayar kapansa da parola
    /// sormadan açılır. Kutunun işareti sonraki parola ekranı için kaydedilir.
    /// </summary>
    /// <returns>Güvenli depoya yazılamadıysa veya eski sır silinemediyse <c>false</c>.</returns>
    public async Task<bool> SetPasswordRememberedAsync(IAccount session, bool remembers)
    {
        var isDone = await Task.Run(() => !remembers ? RequirePassword(session.Id)
            : session is IAccountSession encrypted ? vaults.Remember(encrypted)
            : plain.Remember((IPlainAccount)session));
        if (Find(session.Id) is { } account && account.RemembersPassword != remembers)
        {
            await UpdateAsync(account with { RemembersPassword = remembers });
        }

        return isDone;
    }

    /// <summary>Hesap listesindeki kilit simgesi hesabı kilitlemeden önce sorar mı? Seçim hesaba özeldir (1.1.2).</summary>
    public bool AsksBeforeLocking(Guid accountId) => Find(accountId)?.LocksWithoutAsking != true;

    public async Task SetAsksBeforeLockingAsync(Guid accountId, bool asks)
    {
        if (Find(accountId) is { } account && account.LocksWithoutAsking == asks)
        {
            await UpdateAsync(account with { LocksWithoutAsking = !asks });
        }
    }

    /// <summary>Listedeki parolalı hesap şu an parola sormadan açılır mı?</summary>
    public Task<bool> OpensWithoutPasswordAsync(AccountEntry account) =>
        account.IsEncrypted ? Task.Run(() => vaults.OpensWithoutPassword(account.Id)) : plain.OpensWithoutPasswordAsync(account.Id, account.Folder);

    /// <summary>Listedeki kilit simgesi: hesap hatırlansa da bir sonraki açılışta parola sorulur. "Beni hatırla" işareti korunur.</summary>
    /// <returns>Sır silinemediyse <c>false</c>.</returns>
    public Task<bool> RequirePasswordAsync(Guid accountId) => Task.Run(() => RequirePassword(accountId));

    private bool RequirePassword(Guid accountId)
    {
        plain.ForgetUnlocked(accountId);
        return vaults.RequirePassword(accountId);
    }

    /// <summary>
    /// Hesaptan kilitlemeden çıkar: Mulip açık kaldığı sürece listeden parola sorulmadan yeniden açılır. Anahtar yalnız bellekte
    /// tutulur; Mulip kapanınca, çökünce veya listedeki kilit simgesine basılınca yok olur (1.1.2).
    /// </summary>
    public async Task SignOutAsync(IAccount session)
    {
        if (session is IAccountSession encrypted)
        {
            vaults.KeepUnlocked(encrypted);
        }
        else if (session is IPlainAccount unencrypted)
        {
            plain.KeepUnlocked(unencrypted);
        }

        await LockAsync(session);
    }

    /// <summary>Hesabı kapatır; oturum belirteci bırakılmaz ve hesap hatırlanmıyorsa parola yeniden istenir.</summary>
    public async Task LockAsync(IAccount session)
    {
        vaults.ForgetSession();
        await session.DisposeAsync();
    }

    /// <summary>Var olan hesap klasörünü listeye ekler. Klasörün kimliği doğrulanmadan eklenmez.</summary>
    public async Task<(AccountError Error, Guid Id)> AddFolderAsync(string folder)
    {
        var (error, id, isEncrypted, name) = await IdentifyAsync(folder);
        if (error != AccountError.None)
        {
            return (error, default);
        }

        // Aynı hesabın eski yeri duruyorsa bu bir kopyadır; hangisinin geçerli olduğu tahmin edilmez.
        if (Accounts.FirstOrDefault(entry => entry.Id == id) is { } existing)
        {
            return IsFolderAvailable(existing)
                ? (AccountError.AlreadyRegistered, id)
                : (await SaveAsync(Replace(existing with { Folder = folder, IsEncrypted = isEncrypted })), id);
        }

        name ??= Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        return (await SaveAsync([.. Accounts, new AccountEntry { Id = id, Name = name, Folder = folder, IsEncrypted = isEncrypted }]), id);
    }

    /// <summary>Klasörü taşınmış hesabın yeni yerini kaydeder; başka hesabın klasörü kabul edilmez.</summary>
    public async Task<AccountError> RelocateAsync(Guid accountId, string folder)
    {
        var (error, id, _, _) = await IdentifyAsync(folder);
        if (error != AccountError.None)
        {
            return error;
        }

        return id == accountId && Accounts.FirstOrDefault(entry => entry.Id == id) is { } account
            ? await SaveAsync(Replace(account with { Folder = folder }))
            : AccountError.DifferentAccount;
    }

    /// <summary>Hesabı yalnız listeden kaldırır; klasörüne ve verisine dokunmaz.</summary>
    public async Task<AccountError> RemoveFromListAsync(Guid accountId)
    {
        var error = await SaveAsync([.. Accounts.Where(entry => entry.Id != accountId)]);
        if (error == AccountError.None)
        {
            await RequirePasswordAsync(accountId);
        }

        return error;
    }

    /// <summary>
    /// Hesabı başka bir yere taşır: kopyala, doğrula, aç, kayıt defterini tek yazmada çevir, en son eskisini sil. Kayıt
    /// defteri çevrilene kadar her hata ve kesinti eski klasörü geçerli bırakır.
    /// </summary>
    public Task<AccountChange> MoveAsync(
        IAccount session, string parentFolder, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var error = CheckTarget(session, parentFolder);
        return error != AccountError.None ? Task.FromResult(new AccountChange(error, session))
            : session is IAccountSession encrypted
                ? ReplaceAsync(session, parentFolder, async folder => Widen(await vaults.CopyAsync(encrypted, folder, progress, cancellationToken)))
                : ReplaceAsync(session, parentFolder, async folder => Widen(await plain.CopyAsync((IPlainAccount)session, folder, progress, cancellationToken)));
    }

    /// <summary>Taşıma başlamadan sınanabilen hatalar.</summary>
    public static AccountError CheckTarget(IAccount session, string parentFolder)
    {
        var (target, current) = (Normalize(parentFolder), Normalize(session.Folder));
        return !Directory.Exists(parentFolder) ? AccountError.FolderMissing
            : IsSame(target, current) || target.StartsWith(current.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, PathComparison) ? AccountError.InsideAccount
            : IsSame(target, Path.GetDirectoryName(current)) ? AccountError.SameFolder
            : AccountError.None;
    }

    /// <summary>Ana şifreleme anahtarını yenilemeye hazırlar: iki parolayı sınar, yeni anahtarları bellekte üretir; diske yazmaz.</summary>
    public Task<AccountResult<IPendingAccount>> PrepareRenewalAsync(IAccountSession session, string password, string backupPassword) =>
        vaults.PrepareRenewalAsync(session, password, backupPassword);

    /// <summary>Hesabı yeni ana anahtarla yeniden şifreler. Eski klasörün yanına yazılır ve <see cref="MoveAsync"/> gibi etkinleşir.</summary>
    public async Task<AccountChange> RenewKeyAsync(
        IAccountSession session, IPendingAccount renewed, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var change = await ReplaceAsync(
            session, Path.GetDirectoryName(Normalize(session.Folder)) ?? session.Folder,
            async folder => Widen(await vaults.RenewAsync(session, renewed, folder, progress, cancellationToken)));
        if (change.Error == AccountError.None)
        {
            // Hatırlanan eski ana anahtar artık hesabı açmaz; güvenli depoda da kalmaz.
            await RequirePasswordAsync(change.Session.Id);
        }

        return change;
    }

    /// <summary>
    /// Hesabı kapatır ve bu bilgisayardan siler. Kayıt defterine yazıldığı anda silinmiştir; dosyaları silmek yarıda kalırsa
    /// sonraki açılışta tamamlanır.
    /// </summary>
    /// <returns>Hata olduysa hiçbir şey silinmemiş ve oturum açık kalmıştır.</returns>
    public async Task<(AccountError Error, FolderRemoval? Folder)> DeleteAsync(IAccount session)
    {
        var removed = new FolderToRemove(session.Id, session.Folder, session.IsEncrypted);
        var error = await SaveAsync([.. Accounts.Where(entry => entry.Id != session.Id)], [.. _foldersToRemove, removed]);
        if (error != AccountError.None)
        {
            return (error, null);
        }

        vaults.ForgetSession();
        await session.DisposeAsync();
        vaults.ForgetDevice(session.Id);
        return (AccountError.None, await RemoveFoldersAsync([removed]));
    }

    /// <summary>Hesabın güncel adını ve son açılışını kayıt defterine yazar.</summary>
    public async Task RememberAsync(IAccount session)
    {
        var entry = new AccountEntry
        {
            Id = session.Id,
            Name = session.Profile.Name,
            Folder = session.Folder,
            LastOpenedAt = clock.GetUtcNow(),
            IsEncrypted = session.IsEncrypted,
            RemembersPassword = Find(session.Id)?.RemembersPassword == true,
            LocksWithoutAsking = Find(session.Id)?.LocksWithoutAsking == true,
        };

        // Yazılamazsa hesap yine kullanılır; bu oturumda listede kalır.
        if (await SaveAsync(Replace(entry)) != AccountError.None)
        {
            SetAccounts(Replace(entry));
        }
    }

    private AccountEntry? Find(Guid accountId) => Accounts.FirstOrDefault(entry => entry.Id == accountId);

    /// <summary>Hesabın kayıttaki bir seçimini değiştirir. Yazılamazsa seçim bu oturumda geçerlidir.</summary>
    private async Task UpdateAsync(AccountEntry account)
    {
        var updated = Replace(account);
        if (await SaveAsync(updated) != AccountError.None)
        {
            SetAccounts(updated);
        }
    }

    private List<AccountEntry> Replace(AccountEntry account) =>
        [.. Accounts.Where(entry => entry.Id != account.Id), account];

    private async Task<AccountChange> ReplaceAsync(
        IAccount session, string parentFolder, Func<NewFolder, Task<AccountResult<IAccount>>> create)
    {
        var path = registry.FolderForNewAccount(parentFolder);
        var folder = new NewFolder(path, $"{path}.creating-copy");
        FolderToRemove[] drafts = [new(session.Id, folder.Draft, session.IsEncrypted), new(session.Id, folder.Path, session.IsEncrypted)];

        // Önce nereye yazılacağı kaydedilir: uygulama çökerse yarım kopya açılışta bulunup silinir.
        if (await SaveAsync(Accounts, [.. _foldersToRemove, .. drafts]) is var error and not AccountError.None)
        {
            return new AccountChange(error, session);
        }

        var created = await create(folder);
        if (created.Value is not { } replacement)
        {
            await RemoveFoldersAsync(drafts);
            return new AccountChange(created.Error, session);
        }

        var before = Accounts;
        var old = new FolderToRemove(session.Id, session.Folder, session.IsEncrypted);
        error = await SaveAsync(
            Replace(new AccountEntry
            {
                Id = session.Id, Name = session.Profile.Name, Folder = replacement.Folder, LastOpenedAt = clock.GetUtcNow(), IsEncrypted = session.IsEncrypted,
                RemembersPassword = Find(session.Id)?.RemembersPassword == true, LocksWithoutAsking = Find(session.Id)?.LocksWithoutAsking == true,
            }),
            [.. _foldersToRemove.Except(drafts), old]);
        if (error == AccountError.None && !await IsAccountAtAsync(replacement.Folder, session.Id))
        {
            // Yeni disk tam bu sırada çıkarıldı. Eski klasör henüz silinmedi; ona dönülür.
            error = AccountError.StorageFailed;
            if (await SaveAsync(before, [.. _foldersToRemove.Where(item => item != old), .. drafts]) != AccountError.None)
            {
                return new AccountChange(error, session);
            }
        }

        if (error != AccountError.None)
        {
            await replacement.DisposeAsync();
            await RemoveFoldersAsync(drafts);
            return new AccountChange(error, session);
        }

        vaults.ForgetSession();
        await session.DisposeAsync();
        return new AccountChange(AccountError.None, replacement, await RemoveFoldersAsync([old]));
    }

    private async Task<FolderRemoval> RemoveFoldersAsync(IReadOnlyList<FolderToRemove> folders)
    {
        var (removed, others, isComplete) = (new List<FolderToRemove>(), new List<string>(), true);
        foreach (var item in folders)
        {
            var removal = item.IsEncrypted
                ? await vaults.RemoveFolderAsync(item.AccountId, item.Folder)
                : await plain.RemoveFolderAsync(item.AccountId, item.Folder);
            others.AddRange(removal.OtherFiles);
            isComplete &= removal.IsComplete;
            if (removal.IsComplete)
            {
                removed.Add(item);
            }
        }

        if (removed.Count > 0)
        {
            // Yazılamazsa sonraki açılış klasörü bulamaz ve kaydı o zaman düşürür.
            await SaveAsync(Accounts, [.. _foldersToRemove.Except(removed)]);
        }

        return new FolderRemoval(isComplete, others);
    }

    /// <summary>Yarıda kalan silmeleri tamamlar. Hesabın yeni klasörü görülmeden eski klasörü silinmez.</summary>
    private async Task FinishRemovalsAsync()
    {
        var ready = new List<FolderToRemove>();
        foreach (var item in _foldersToRemove)
        {
            if (Accounts.FirstOrDefault(entry => entry.Id == item.AccountId) is not { } active)
            {
                vaults.ForgetDevice(item.AccountId);
                ready.Add(item);
            }
            else if (await IsAccountAtAsync(active.Folder, active.Id))
            {
                ready.Add(item);
            }
        }

        if (ready.Count > 0)
        {
            await RemoveFoldersAsync(ready);
        }
    }

    /// <summary>Klasördeki hesabı türüyle tanır: <c>header</c> şifreli, <c>account.json</c> şifresiz hesaptır.</summary>
    /// <returns>Şifresiz hesabın adı okunabilir; şifreli hesabınki şifreli olduğu için <c>null</c>.</returns>
    private async Task<(AccountError Error, Guid Id, bool IsEncrypted, string? Name)> IdentifyAsync(string folder)
    {
        var (plainError, card) = await plain.ReadCardAsync(folder);
        if (plainError != AccountError.NotAnAccount)
        {
            return (plainError, card?.Id ?? default, false, card?.Name);
        }

        var (error, id) = await vaults.IdentifyAsync(folder);
        return (error, id, true, null);
    }

    private async Task<bool> IsAccountAtAsync(string folder, Guid id) => await IdentifyAsync(folder) is (AccountError.None, var found, _, _) && found == id;

    private static AccountResult<IAccount> Widen<T>(AccountResult<T> result)
        where T : class, IAccount =>
        new(result.Error, result.Value);

    private static StringComparison PathComparison =>
        OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static bool IsSame(string first, string? second) => second is not null && Normalize(first).Equals(Normalize(second), PathComparison);

    private Task<AccountError> SaveAsync(IReadOnlyList<AccountEntry> accounts) => SaveAsync(accounts, _foldersToRemove);

    private async Task<AccountError> SaveAsync(IReadOnlyList<AccountEntry> accounts, IReadOnlyList<FolderToRemove> foldersToRemove)
    {
        if (!IsRegistryAvailable)
        {
            return AccountError.StorageFailed;
        }

        try
        {
            // Listedeki bir hesabın klasörü hiçbir zaman silinecekler arasında kalmaz.
            foldersToRemove = [.. foldersToRemove.Where(item => !accounts.Any(entry => IsSame(entry.Folder, item.Folder)))];
            await registry.SaveAsync(new AccountList(accounts, foldersToRemove));
            SetAccounts(accounts);
            _foldersToRemove = foldersToRemove;
            return AccountError.None;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account-registry", exception);
            return AccountError.StorageFailed;
        }
    }

    private void SetAccounts(IReadOnlyList<AccountEntry> accounts) =>
        Accounts = [.. accounts.OrderByDescending(entry => entry.LastOpenedAt ?? DateTimeOffset.MinValue)];
}
