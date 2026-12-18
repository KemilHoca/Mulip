using Mulip.Application.Diagnostics;

namespace Mulip.Application.Accounts;

/// <summary>Hesap listesini yönetir; hesapları oluşturur, açar ve normal kapanıştan sonra sürdürür.</summary>
public sealed class AccountService(IAccountRegistry registry, IAccountVaults vaults, TimeProvider clock)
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
        var created = await vaults.CreateAsync(pending, progress, cancellationToken);
        if (created.Value is { } session)
        {
            vaults.ForgetSession();
            await RememberAsync(session);
        }

        return created;
    }

    /// <summary>Listedeki hesabı verilen sırla açar ve son açılan hesap olarak hatırlar.</summary>
    public async Task<AccountResult<IAccountSession>> OpenAsync(Guid accountId, Credential credential)
    {
        if (Accounts.FirstOrDefault(entry => entry.Id == accountId) is not { } account)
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

    /// <summary>Uygulama normal kapatılmışsa son hesabı parola sormadan açar.</summary>
    public async Task<IAccountSession?> TryResumeAsync()
    {
        var session = await vaults.TryResumeAsync(id => Accounts.FirstOrDefault(entry => entry.Id == id)?.Folder);
        if (session is not null)
        {
            await RememberAsync(session);
        }

        return session;
    }

    /// <summary>Elle kilitleme veya hesap değiştirme: oturum belirteci bırakılmaz, parola yeniden istenir.</summary>
    public async Task LockAsync(IAccountSession session)
    {
        vaults.ForgetSession();
        await session.DisposeAsync();
    }

    /// <summary>Var olan hesap klasörünü listeye ekler. Klasörün kimliği doğrulanmadan eklenmez.</summary>
    public async Task<(AccountError Error, Guid Id)> AddFolderAsync(string folder)
    {
        var (error, id) = await vaults.IdentifyAsync(folder);
        if (error != AccountError.None)
        {
            return (error, default);
        }

        // Aynı hesabın eski yeri duruyorsa bu bir kopyadır; hangisinin geçerli olduğu tahmin edilmez.
        if (Accounts.FirstOrDefault(entry => entry.Id == id) is { } existing)
        {
            return IsFolderAvailable(existing)
                ? (AccountError.AlreadyRegistered, id)
                : (await SaveAsync(Replace(existing with { Folder = folder })), id);
        }

        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        return (await SaveAsync([.. Accounts, new AccountEntry { Id = id, Name = name, Folder = folder }]), id);
    }

    /// <summary>Klasörü taşınmış hesabın yeni yerini kaydeder; başka hesabın klasörü kabul edilmez.</summary>
    public async Task<AccountError> RelocateAsync(Guid accountId, string folder)
    {
        var (error, id) = await vaults.IdentifyAsync(folder);
        if (error != AccountError.None)
        {
            return error;
        }

        return id == accountId && Accounts.FirstOrDefault(entry => entry.Id == id) is { } account
            ? await SaveAsync(Replace(account with { Folder = folder }))
            : AccountError.DifferentAccount;
    }

    /// <summary>Hesabı yalnız listeden kaldırır; klasörüne ve verisine dokunmaz.</summary>
    public Task<AccountError> RemoveFromListAsync(Guid accountId) =>
        SaveAsync([.. Accounts.Where(entry => entry.Id != accountId)]);

    /// <summary>
    /// Hesabı başka bir yere taşır: kopyala, doğrula, aç, kayıt defterini tek yazmada çevir, en son eskisini sil. Kayıt
    /// defteri çevrilene kadar her hata ve kesinti eski klasörü geçerli bırakır.
    /// </summary>
    public Task<AccountChange> MoveAsync(
        IAccountSession session, string parentFolder, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var error = CheckTarget(session, parentFolder);
        return error == AccountError.None
            ? ReplaceAsync(session, parentFolder, folder => vaults.CopyAsync(session, folder, progress, cancellationToken))
            : Task.FromResult(new AccountChange(error, session));
    }

    /// <summary>Taşıma başlamadan sınanabilen hatalar.</summary>
    public static AccountError CheckTarget(IAccountSession session, string parentFolder)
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
    public Task<AccountChange> RenewKeyAsync(
        IAccountSession session, IPendingAccount renewed, IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
        ReplaceAsync(
            session, Path.GetDirectoryName(Normalize(session.Folder)) ?? session.Folder,
            folder => vaults.RenewAsync(session, renewed, folder, progress, cancellationToken));

    /// <summary>
    /// Hesabı kapatır ve bu bilgisayardan siler. Kayıt defterine yazıldığı anda silinmiştir; dosyaları silmek yarıda kalırsa
    /// sonraki açılışta tamamlanır.
    /// </summary>
    /// <returns>Hata olduysa hiçbir şey silinmemiş ve oturum açık kalmıştır.</returns>
    public async Task<(AccountError Error, FolderRemoval? Folder)> DeleteAsync(IAccountSession session)
    {
        var removed = new FolderToRemove(session.Id, session.Folder);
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
    public async Task RememberAsync(IAccountSession session)
    {
        var entry = new AccountEntry
        {
            Id = session.Id,
            Name = session.Profile.Name,
            Folder = session.Folder,
            LastOpenedAt = clock.GetUtcNow(),
        };

        // Yazılamazsa hesap yine kullanılır; bu oturumda listede kalır.
        if (await SaveAsync(Replace(entry)) != AccountError.None)
        {
            SetAccounts(Replace(entry));
        }
    }

    private List<AccountEntry> Replace(AccountEntry account) =>
        [.. Accounts.Where(entry => entry.Id != account.Id), account];

    private async Task<AccountChange> ReplaceAsync(
        IAccountSession session, string parentFolder, Func<NewFolder, Task<AccountResult<IAccountSession>>> create)
    {
        var path = registry.FolderForNewAccount(parentFolder);
        var folder = new NewFolder(path, $"{path}.creating-copy");
        FolderToRemove[] drafts = [new(session.Id, folder.Draft), new(session.Id, folder.Path)];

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
        var old = new FolderToRemove(session.Id, session.Folder);
        error = await SaveAsync(
            Replace(new AccountEntry { Id = session.Id, Name = session.Profile.Name, Folder = replacement.Folder, LastOpenedAt = clock.GetUtcNow() }),
            [.. _foldersToRemove.Except(drafts), old]);
        if (error == AccountError.None && await vaults.IdentifyAsync(replacement.Folder) != (AccountError.None, session.Id))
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
            var removal = await vaults.RemoveFolderAsync(item.AccountId, item.Folder);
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
            else if (await vaults.IdentifyAsync(active.Folder) == (AccountError.None, active.Id))
            {
                ready.Add(item);
            }
        }

        if (ready.Count > 0)
        {
            await RemoveFoldersAsync(ready);
        }
    }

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
