namespace Mulip.Infrastructure.Accounts;

/// <summary>Hesap klasörünü gezer. Başka yere giden bağlantıların (junction) içine girmez; oradaki dosyalar hesabın değildir.</summary>
internal static class AccountFilesWalker
{
    /// <returns>Klasöre göreli yollar; <paramref name="isOwn"/> tanıdıkları ve ötekiler.</returns>
    /// <exception cref="IOException">Klasör okunamadı.</exception>
    public static (IReadOnlyList<string> Own, IReadOnlyList<string> Other) List(string folder, Func<string, bool> isOwn)
    {
        var (own, other) = (new List<string>(), new List<string>());
        Visit(folder);
        return (own, other);

        void Visit(string directory)
        {
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                var path = Path.GetRelativePath(folder, file);
                (isOwn(path) ? own : other).Add(path);
            }

            foreach (var child in Directory.EnumerateDirectories(directory))
            {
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

    public static void RemoveEmptyDirectories(string directory)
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
}
