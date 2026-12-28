using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Core.Library;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Backup;

namespace Mulip.Infrastructure.Media;

/// <summary>
/// Kayıtların gösterdiği görselleri ve sözleri açarak denetler, sahipsiz dosyaları bildirir. Hiçbir dosyayı silmez.
/// </summary>
internal static class FileInspector
{
    /// <summary>Bir megabaytlık parçalar arasındaki bekleme: hız saniyede yaklaşık 100-150 MB'ı aşmaz.</summary>
    private const int PauseBetweenParts = 5;

    /// <param name="photoId">Hesabın profil fotoğrafı; kütüphanede kaydı olmadığı için ayrıca verilir.</param>
    public static IEnumerable<IntegrityFinding> Inspect(IFileStore artwork, IFileStore lyrics, LibraryData library, Guid? photoId = null)
    {
        var expected = library.AllFiles().ToLookup(file => file.Kind, file => file.Id);
        return Inspect(artwork, expected[ManagedFileKind.Artwork].Concat(photoId is { } photo ? [photo] : Array.Empty<Guid>()), ".jpg", IntegrityProblem.MissingArtwork)
            .Concat(Inspect(lyrics, expected[ManagedFileKind.Lyrics], ".json", IntegrityProblem.MissingLyrics));
    }

    /// <summary>
    /// Şifreli medyanın her parçasını çözerek doğrular. Denetim oynatmayı bozmasın diye diski sürekli meşgul etmez.
    /// </summary>
    /// <param name="throwIfUnavailable">Hesap kilitlendiyse veya klasörü kaybolduysa <see cref="IOException"/> atar.</param>
    /// <returns>Sağlam dosyaların çözülmüş boyu; bozuk veya okunamayan dosyada <c>null</c>.</returns>
    /// <exception cref="IOException">Klasör okunamadı.</exception>
    public static IReadOnlyDictionary<AccountFile, long?> VerifyMedia(
        AccountFileStores files, Action throwIfUnavailable, CancellationToken cancellationToken)
    {
        var results = new Dictionary<AccountFile, long?>();
        foreach (var file in files.ListMedia())
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                results[file] = files.MediaOf(file.Kind).Verify(
                    file.Id, cancellationToken, () => cancellationToken.WaitHandle.WaitOne(PauseBetweenParts));
            }
            catch (InvalidDataException)
            {
                results[file] = null;
            }
            catch (FileNotFoundException)
            {
                // Denetim sürerken silindi.
                throwIfUnavailable();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Diskin okuyamadığı tek dosya denetimin geri kalanını durdurmaz.
                throwIfUnavailable();
                results[file] = null;
            }
        }

        return results;
    }

    /// <param name="verified"><see cref="VerifyMedia"/> sonucu.</param>
    public static IEnumerable<IntegrityFinding> InspectMedia(
        AccountFileStores files, IReadOnlyDictionary<AccountFile, long?> verified, LibraryData library)
    {
        var expected = library.AllMedia().ToDictionary(media => new AccountFile(BackupFileKind.Music, media.Id), media => media.Archive.SizeBytes);
        foreach (var video in library.AllVideos())
        {
            expected.TryAdd(new AccountFile(BackupFileKind.Video, video.Id), video.Info.SizeBytes);
        }

        foreach (var canvas in library.AllCanvases())
        {
            expected.TryAdd(new AccountFile(BackupFileKind.Canvas, canvas.Id), canvas.Info.SizeBytes);
        }

        var existing = files.ListMedia().ToHashSet();
        foreach (var (file, size) in expected)
        {
            // Denetim başladıktan sonra eklenen dosya, yazılırken zaten doğrulanmıştır.
            if (!existing.Contains(file) || (verified.TryGetValue(file, out var actual) && actual != size))
            {
                yield return new(
                    file.Kind == BackupFileKind.Music ? IntegrityProblem.MissingMedia : IntegrityProblem.MissingVideo,
                    IntegrityAction.LeftUntouched, $"{file.Id:D}");
            }
        }

        foreach (var file in existing.Where(file => !expected.ContainsKey(file)))
        {
            yield return new(IntegrityProblem.OrphanedMedia, IntegrityAction.LeftUntouched, $"{file.Id:D}");
        }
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
