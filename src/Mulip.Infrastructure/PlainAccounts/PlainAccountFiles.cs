using System.Text.RegularExpressions;
using Mulip.Application.Accounts;
using Mulip.Application.Diagnostics;
using Mulip.Infrastructure.Accounts;

namespace Mulip.Infrastructure.PlainAccounts;

/// <summary>
/// Şifresiz hesap klasöründe Mulip'in yazdığı dosyaları tanır ve yalnız onları siler veya taşır. Kullanıcının koyduğu
/// dosyalar tanınmaz; silinmez ve taşınmaz. Yeni bir dosya türü eklenirse buraya da eklenmelidir.
/// </summary>
internal static partial class PlainAccountFiles
{
    public static readonly string LockFile = Path.Combine("Operations", "session.lock");

    /// <returns>Klasöre göreli yollar; Mulip'in yazdıkları ve ötekiler.</returns>
    /// <exception cref="IOException">Klasör okunamadı.</exception>
    public static (IReadOnlyList<string> Own, IReadOnlyList<string> Other) List(string folder) => AccountFilesWalker.List(folder, IsOwn);

    public static bool IsOwn(string relativePath) => OwnFile().IsMatch(relativePath.Replace('\\', '/'));

    /// <summary>Taşımada ve yedekte yer almayan, yalnız o anki oturuma ait dosyalar.</summary>
    public static bool IsTransient(string relativePath) => TransientFile().IsMatch(relativePath.Replace('\\', '/'));

    /// <summary>
    /// Önce <c>account.json</c> silinir: bu andan sonra klasör hesap sayılmaz, yarım kalsa da açılmaz. Boş kimlik,
    /// tamamlanmamış bir kurulum taslağıdır; klasörde tamamlanmış bir hesap varsa ona dokunulmaz.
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
            var (error, document) = await PlainAccountDocument.ReadAsync(folder).ConfigureAwait(false);
            if (document is not null && (accountId == Guid.Empty || document.AccountId != accountId))
            {
                return new FolderRemoval(true, []);
            }

            if (error == AccountError.NewerVersion)
            {
                return new FolderRemoval(true, []);
            }

            var (own, other) = List(folder);
            var isComplete = true;
            foreach (var path in own.OrderBy(path => path != PlainAccountDocument.FileName))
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

            AccountFilesWalker.RemoveEmptyDirectories(folder);
            return new FolderRemoval(isComplete, other);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account-remove", exception);
            return new FolderRemoval(false, []);
        }
    }

    private const string Id = "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}";
    private const string Corrupt = @"(\.corrupt-\d{8}T\d{9}Z)?";
    private const string Documents = "settings|playback|integrity|goals|smart-mix|operations|search-index|notifications|window";

    /// <summary>Sondaki seçenek, yazılırken yarım kalan geçici dosyalardır.</summary>
    [GeneratedRegex(
        $@"^(account\.json|library(\.previous|\.v\d+)?\.json|library\.corrupt-\d{{8}}T\d{{9}}Z\.json|({Documents}){Corrupt}\.json"
        + $@"|History/\d{{4}}/\d{{2}}{Corrupt}\.json"
        + $@"|Music/{Id}\.(flac|mp3|m4a)|Artwork/{Id}\.jpg|Lyrics/{Id}\.json|Videos/{Id}\.mp4|Canvas/{Id}\.mp4"
        + @"|Import/(import-session\.json|work/[0-9a-f]{32}\.[a-z0-9]+|video/[0-9a-f]{32}\.mp4)"
        + @"|Operations/(session\.lock|merge\.json|merge-[0-9a-f]{32}/(media|data)/[A-Za-z0-9/._-]+)"
        + @"|Recovery/before-merge-[0-9TZ]+/[^/]+\.json|Recovery/before-merge-[0-9TZ]+/History/\d{4}/\d{2}\.json)"
        + @"(\.[0-9a-f]{32}\.tmp)?$")]
    private static partial Regex OwnFile();

    [GeneratedRegex(@"(^Operations/session\.lock$|^Import/(work|video)/|\.tmp$)")]
    private static partial Regex TransientFile();
}
