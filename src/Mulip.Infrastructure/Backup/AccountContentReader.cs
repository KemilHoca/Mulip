using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Application.Storage;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Accounts;

namespace Mulip.Infrastructure.Backup;

/// <summary>Hesabın belgelerini birleştirilecek kayıtlara çevirir; açık hesap ve yedek aynı yoldan okunur.</summary>
internal static class AccountContentReader
{
    /// <summary>Yeni bilgisayara taşınmayan veya birleştirilmeyen belgeler yedekte bulunsa da burada okunmaz.</summary>
    /// <returns>Kütüphane veya profil okunamıyorsa <c>null</c>.</returns>
    public static async Task<AccountContent?> ReadAsync(
        Func<string, CancellationToken, Task<byte[]?>> read, IEnumerable<string> names, CancellationToken cancellationToken)
    {
        try
        {
            var (library, _) = await EncryptedLibraryRepository.ReadAsync(read, cancellationToken).ConfigureAwait(false);
            var profile = await read(VaultDocuments.Profile, cancellationToken).ConfigureAwait(false);
            if (library is null || profile is null)
            {
                return null;
            }

            var history = new Dictionary<string, HistoryMonth>();
            foreach (var name in names.Where(name => name.StartsWith(DocumentNames.HistoryPrefix, StringComparison.Ordinal)))
            {
                if (await OptionalAsync<HistoryMonth>(name).ConfigureAwait(false) is { } month && ListeningHistory.IsValid(month))
                {
                    history[name] = month;
                }
            }

            return new AccountContent
            {
                Library = library,
                Profile = VaultDocument<AccountProfile>.Parse(profile),
                Preferences = await OptionalAsync<AppPreferences>(VaultDocuments.Settings).ConfigureAwait(false) ?? AppPreferences.Default,
                History = history,
                Goals = await OptionalAsync<GoalBook>(DocumentNames.Goals).ConfigureAwait(false) is { } goals && goals.IsValid() ? goals : GoalBook.Empty,
                Mix = await OptionalAsync<MixSettings>(DocumentNames.Mix).ConfigureAwait(false) is { } mix && mix.IsValid() ? mix : MixSettings.Default,
                Operations = await OptionalAsync<OperationBook>(DocumentNames.Operations).ConfigureAwait(false) ?? new OperationBook([]),
            };
        }
        catch (Exception exception) when (exception is VaultDamagedException or JsonException)
        {
            return null;
        }

        // Bu belgeler bozuksa kütüphane yine birleştirilir; bozuk belgenin kopyasını hesap açılırken kendi servisi ayırmıştır.
        async Task<T?> OptionalAsync<T>(string name)
            where T : class
        {
            try
            {
                return await read(name, cancellationToken).ConfigureAwait(false) is { } content ? VaultDocument<T>.Parse(content) : null;
            }
            catch (Exception exception) when (exception is VaultDamagedException or JsonException)
            {
                return null;
            }
        }
    }

    public static Dictionary<string, byte[]> Serialize(AccountContent content)
    {
        var documents = EncryptedLibraryRepository.Serialize(content.Library);
        documents[VaultDocuments.Profile] = VaultDocument<AccountProfile>.Serialize(content.Profile);
        documents[VaultDocuments.Settings] = VaultDocument<AppPreferences>.Serialize(content.Preferences);
        documents[DocumentNames.Goals] = VaultDocument<GoalBook>.Serialize(content.Goals);
        documents[DocumentNames.Mix] = VaultDocument<MixSettings>.Serialize(content.Mix);
        documents[DocumentNames.Operations] = VaultDocument<OperationBook>.Serialize(content.Operations);
        foreach (var (name, month) in content.History)
        {
            documents[name] = VaultDocument<HistoryMonth>.Serialize(month);
        }

        return documents;
    }
}
