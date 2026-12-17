using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Core.Library;

namespace Mulip.Infrastructure.Media;

/// <summary>
/// Kayıtların gösterdiği görselleri ve sözleri açarak denetler, sahipsiz dosyaları bildirir. Hiçbir dosyayı silmez.
/// </summary>
internal static class FileInspector
{
    /// <param name="photoId">Hesabın profil fotoğrafı; kütüphanede kaydı olmadığı için ayrıca verilir.</param>
    public static IEnumerable<IntegrityFinding> Inspect(IFileStore artwork, IFileStore lyrics, LibraryData library, Guid? photoId = null)
    {
        var expected = library.AllFiles().ToLookup(file => file.Kind, file => file.Id);
        return Inspect(artwork, expected[ManagedFileKind.Artwork].Concat(photoId is { } photo ? [photo] : Array.Empty<Guid>()), ".jpg", IntegrityProblem.MissingArtwork)
            .Concat(Inspect(lyrics, expected[ManagedFileKind.Lyrics], ".json", IntegrityProblem.MissingLyrics));
    }

    private static IEnumerable<IntegrityFinding> Inspect(
        IFileStore store, IEnumerable<Guid> files, string extension, IntegrityProblem missing)
    {
        var expected = files.ToHashSet();
        var existing = store.List().ToHashSet();
        foreach (var id in expected)
        {
            if (!existing.Contains(id) || !IsReadable(store, id))
            {
                yield return new(missing, IntegrityAction.LeftUntouched, $"{id:D}{extension}");
            }
        }

        foreach (var id in existing.Where(id => !expected.Contains(id)))
        {
            yield return new(IntegrityProblem.OrphanedMedia, IntegrityAction.LeftUntouched, $"{id:D}{extension}");
        }
    }

    private static bool IsReadable(IFileStore store, Guid id)
    {
        try
        {
            using var stream = store.Open(id);
            return true;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
