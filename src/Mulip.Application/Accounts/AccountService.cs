using Mulip.Application.Diagnostics;

namespace Mulip.Application.Accounts;

/// <summary>Hesap listesini yönetir; hesapları oluşturur, açar ve normal kapanıştan sonra sürdürür.</summary>
public sealed class AccountService(IAccountRegistry registry, IAccountVaults vaults, TimeProvider clock)
{
    /// <summary>Son açılan hesap baştadır.</summary>
    public IReadOnlyList<AccountEntry> Accounts { get; private set; } = [];

    /// <summary>Kayıt defteri okunamadıysa liste eksik olabilir ve üzerine yazılmaz.</summary>
    public bool IsRegistryAvailable { get; private set; } = true;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            SetAccounts(await registry.LoadAsync(cancellationToken));
            IsRegistryAvailable = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account-registry", exception);
            IsRegistryAvailable = false;
        }
    }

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

    private async Task<AccountError> SaveAsync(IReadOnlyList<AccountEntry> accounts)
    {
        if (!IsRegistryAvailable)
        {
            return AccountError.StorageFailed;
        }

        try
        {
            await registry.SaveAsync(accounts);
            SetAccounts(accounts);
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
