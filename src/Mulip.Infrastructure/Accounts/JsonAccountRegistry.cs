using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Accounts;

/// <summary><c>AccountRegistry/registry.json</c>: hesapların adı, yeri ve son açılışı. Sır içermez.</summary>
public sealed class JsonAccountRegistry(MulipDataPaths paths, IAccountVaults vaults) : IAccountRegistry
{
    public async Task<AccountList> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await File.ReadAllBytesAsync(paths.AccountRegistryFile, cancellationToken).ConfigureAwait(false);
            if (JsonSerializer.Deserialize<RegistryDocument>(content, MulipJson.Options) is { SchemaVersion: 1 } document
                && !document.Accounts.Contains(null!))
            {
                return new AccountList(document.Accounts, [.. (document.FoldersToRemove ?? []).OfType<FolderToRemove>()]);
            }
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return await FindInDefaultFolderAsync().ConfigureAwait(false);
        }
        catch (JsonException)
        {
            // Aşağıda kopyası saklanır ve yeniden kurulur.
        }

        File.Copy(paths.AccountRegistryFile, Path.Combine(
            Path.GetDirectoryName(paths.AccountRegistryFile)!, $"registry.corrupt-{DateTime.UtcNow:yyyyMMdd'T'HHmmssfff'Z'}.json"));
        return await FindInDefaultFolderAsync().ConfigureAwait(false);
    }

    public Task SaveAsync(AccountList list, CancellationToken cancellationToken = default) =>
        AtomicFileWriter.WriteAsync(
            paths.AccountRegistryFile,
            JsonSerializer.SerializeToUtf8Bytes(new RegistryDocument(1, list.Accounts, list.FoldersToRemove.Count == 0 ? null : list.FoldersToRemove), MulipJson.Options),
            cancellationToken);

    public string FolderForNewAccount(string? parentFolder) =>
        Path.Combine(parentFolder ?? paths.AccountsDirectory, $"Mulip-{Guid.NewGuid():N}");

    /// <summary>Kayıt defteri yoksa hesap verisi kaybolmuş değildir; varsayılan klasördeki hesaplar yeniden listelenir.</summary>
    private async Task<AccountList> FindInDefaultFolderAsync()
    {
        if (!Directory.Exists(paths.AccountsDirectory))
        {
            return new AccountList([], []);
        }

        var found = new List<AccountEntry>();
        foreach (var folder in Directory.GetDirectories(paths.AccountsDirectory).Where(folder => !folder.Contains(".creating-")))
        {
            var (error, id) = await vaults.IdentifyAsync(folder).ConfigureAwait(false);
            if (error == AccountError.None && found.All(entry => entry.Id != id))
            {
                // Gerçek ad şifrelidir; hesap açılınca güncellenir.
                found.Add(new AccountEntry { Id = id, Name = $"Mulip {id.ToString()[..8]}", Folder = folder });
            }
        }

        return new AccountList(found, []);
    }

    /// <param name="FoldersToRemove">Aşama 12'de eklendi; yoksa silinecek klasör yoktur.</param>
    private sealed record RegistryDocument(
        int SchemaVersion, IReadOnlyList<AccountEntry> Accounts, IReadOnlyList<FolderToRemove>? FoldersToRemove = null);
}
