using Mulip.Application.Workspaces;

namespace Mulip.Infrastructure.Storage;

/// <summary>Veri alanındaki dosyaların boyutunu türlerine göre toplar. Dosyaların içini okumaz; şifreli hesapta da anahtar istemez.</summary>
internal static class StorageMeter
{
    /// <param name="files">Klasöre göreli yollar; türü ilk klasörün adı belirler.</param>
    public static StorageUsage Measure(string folder, IEnumerable<string> files)
    {
        long songs = 0, videos = 0, images = 0, other = 0;
        foreach (var path in files)
        {
            var file = new FileInfo(Path.Combine(folder, path));

            // Ölçüm sürerken silinen veya adı değişen dosya sayılmaz.
            var size = file.Exists ? file.Length : 0;
            switch (path.Split(Path.DirectorySeparatorChar)[0])
            {
                case "Music":
                    songs += size;
                    break;
                case "Videos" or "Canvas":
                    videos += size;
                    break;
                case "Artwork":
                    images += size;
                    break;
                default:
                    other += size;
                    break;
            }
        }

        return new StorageUsage(songs, videos, images, other);
    }
}
