using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Core.Library;

namespace Mulip.Infrastructure.Media;

/// <summary>Kayıtların gösterdiği görselleri açarak denetler ve sahipsiz dosyaları bildirir. Hiçbir dosyayı silmez.</summary>
internal static class ArtworkInspector
{
    public static IEnumerable<IntegrityFinding> Inspect(IArtworkStore store, LibraryData library)
    {
        var expected = library.AllArtworkIds().ToHashSet();
        var existing = store.List().ToHashSet();
        foreach (var id in expected)
        {
            if (!existing.Contains(id) || !IsReadable(store, id))
            {
                yield return new(IntegrityProblem.MissingArtwork, IntegrityAction.LeftUntouched, $"{id:D}.jpg");
            }
        }

        foreach (var id in existing.Where(id => !expected.Contains(id)))
        {
            yield return new(IntegrityProblem.OrphanedMedia, IntegrityAction.LeftUntouched, $"{id:D}.jpg");
        }
    }

    private static bool IsReadable(IArtworkStore store, Guid id)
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
