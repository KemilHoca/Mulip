using System.Text.RegularExpressions;
using Mulip.Application.Accounts;
using Mulip.Application.Diagnostics;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Hesap klasöründe Mulip'in yazdığı dosyaları tanır ve yalnız onları siler. Kullanıcının koyduğu dosyalar tanınmaz;
/// silinmez ve taşınmaz.
/// </summary>
internal static partial class AccountFiles
{
    public static readonly string LockFile = Path.Combine("Operations", "session.lock");

    /// <summary>Kayıt belgesi mi? Ör. <c>Data/songs.{kimlik}.json.enc</c>.</summary>
    public static bool IsDocument(string path) => Document().IsMatch(path.Replace('\\', '/'));

    /// <returns>Klasöre göreli yollar; Mulip'in yazdıkları ve ötekiler.</returns>
    /// <exception cref="IOException">Klasör okunamadı.</exception>
    public static (IReadOnlyList<string> Own, IReadOnlyList<string> Other) List(string folder)
    {
        var (own, other) = (new List<string>(), new List<string>());
        Visit(folder);
        return (own, other);

        void Visit(string directory)
        {
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                var path = Path.GetRelativePath(folder, file);
                (OwnFile().IsMatch(path.Replace('\\', '/')) ? own : other).Add(path);
            }

            foreach (var child in Directory.EnumerateDirectories(directory))
            {
                // Başka yere giden bağlantının içine girilmez; oradaki dosyalar hesabın değildir.
                if (new DirectoryInfo(child).LinkTarget is null)
                {
                    Visit(child);
                }
                else
                {
                    other.Add(Path.GetRelativePath(folder, child));
                }
            }
        }
    }

    /// <summary>
    /// Önce anahtar zarflarını (başlığı) siler: bu andan sonra yarım kalsa bile geri kalan dosyaları kimse açamaz.
    /// </summary>
    public static async Task<FolderRemoval> RemoveAsync(Guid accountId, string folder, Action<string>? stepReached)
    {
        if (!Directory.Exists(folder))
        {
            // Üst klasör yerindeyse silinmiştir; o da yoksa disk takılı değildir ve sonra yeniden denenir.
            return new FolderRemoval(Directory.Exists(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(folder))), []);
        }

        try
        {
            if (await new HeaderStore(folder).ReadAsync().ConfigureAwait(false) is { } header && header.AccountId != accountId)
            {
                return new FolderRemoval(true, []);
            }

            var (own, other) = List(folder);
            var isComplete = true;
            foreach (var path in own.OrderBy(path => Path.GetFileName(path) != AccountVault.HeaderFile))
            {
                try
                {
                    File.Delete(Path.Combine(folder, path));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Errors.Report("account-remove", exception);
                    isComplete = false;
                }

                stepReached?.Invoke("removed");
            }

            RemoveEmptyDirectories(folder);
            return new FolderRemoval(isComplete, other);
        }
        catch (NewerFormatException)
        {
            return new FolderRemoval(true, []);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account-remove", exception);
            return new FolderRemoval(false, []);
        }
    }

    private static void RemoveEmptyDirectories(string directory)
    {
        foreach (var child in Directory.EnumerateDirectories(directory).Where(child => new DirectoryInfo(child).LinkTarget is null).ToList())
        {
            RemoveEmptyDirectories(child);
        }

        if (!Directory.EnumerateFileSystemEntries(directory).Any())
        {
            Directory.Delete(directory);
        }
    }

    private const string DocumentName = @"[a-z][a-z0-9-]*\.[0-9a-f]{32}\.json\.enc";
    private const string Media = @"(Artwork/[0-9a-f-]{36}\.jpg\.enc|Lyrics/[0-9a-f-]{36}\.json\.enc)";

    [GeneratedRegex($@"^((Data|Trash|Tombstones|Operations|Index|Recovery|History/\d{{4}}/\d{{2}})/)?{DocumentName}$")]
    private static partial Regex Document();

    /// <summary>Sondaki seçenek, yazılırken yarım kalan geçici dosyalardır.</summary>
    [GeneratedRegex(
        $@"^(header|manifest(\.previous)?\.json\.enc|((Data|Trash|Tombstones|Operations|Index|Recovery|History/\d{{4}}/\d{{2}})/)?{DocumentName}"
        + $@"|{Media}|Operations/(journal\.json|merge\.json|session\.lock|merge-[0-9a-f]{{32}}/{Media})"
        + $@"|Recovery/(header|manifest\.json\.enc|(damaged-|version|before-merge-)[^/]*/(manifest\.json\.enc|{DocumentName})))(\.[0-9a-f]{{32}}\.tmp)?$")]
    private static partial Regex OwnFile();
}
