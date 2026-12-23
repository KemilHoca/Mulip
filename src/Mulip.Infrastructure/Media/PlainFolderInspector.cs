using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Infrastructure.Library;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Media;

/// <summary>Şifresiz veri alanının (Demo veya şifresiz hesap) tam bütünlük denetimi. Hiçbir dosyayı silmez veya onarmaz.</summary>
internal static class PlainFolderInspector
{
    /// <param name="photoId">Hesabın profil fotoğrafı; kütüphanede kaydı olmadığı için ayrıca verilir.</param>
    public static async Task<IReadOnlyList<IntegrityFinding>> InspectAsync(
        PlainFolderLayout folder, IMediaStore media, IVideoStore videos, IFileStore artwork, IFileStore lyrics,
        Guid? photoId, CancellationToken cancellationToken)
    {
        // Ayrı bir okuyucu kullanılır; açık kütüphanenin "son bilinen içerik" bilgisi değişmez.
        var reader = new JsonLibraryRepository(folder);
        var findings = new List<IntegrityFinding>();
        var library = await reader.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (library.Status == LibraryLoadStatus.Corrupt)
        {
            findings.Add(Untouched(IntegrityProblem.DamagedFile, folder.LibraryFile));
        }
        else if (library.Status == LibraryLoadStatus.Unavailable)
        {
            throw new IOException("Kütüphane okunamadı.");
        }

        if (File.Exists(folder.PreviousLibraryFile)
            && await reader.LoadPreviousAsync(cancellationToken).ConfigureAwait(false) is null)
        {
            findings.Add(Untouched(IntegrityProblem.DamagedFile, folder.PreviousLibraryFile));
        }

        if (library.Status == LibraryLoadStatus.Loaded)
        {
            findings.AddRange(await Task.Run(
                () => InspectMedia(library.Data, media, videos, artwork, lyrics, photoId), cancellationToken).ConfigureAwait(false));
        }

        return findings;
    }

    /// <summary>Müzik ve video dosyalarının varlığını ve boyutunu kayıtla karşılaştırır.</summary>
    private static List<IntegrityFinding> InspectMedia(
        LibraryData library, IMediaStore media, IVideoStore videos, IFileStore artwork, IFileStore lyrics, Guid? photoId)
    {
        var findings = new List<IntegrityFinding>();
        foreach (var item in library.AllMedia())
        {
            var file = new FileInfo(media.PathOf(item.Id));
            if (!file.Exists || file.Length != item.Archive.SizeBytes)
            {
                findings.Add(Untouched(IntegrityProblem.MissingMedia, $"{item.Id:D}{ArchiveFormat.ExtensionOf(item.Archive)}"));
            }
        }

        var audioIds = library.AllMedia().Select(item => item.Id).ToHashSet();
        findings.AddRange(media.List().Where(id => !audioIds.Contains(id))
            .Select(id => Untouched(IntegrityProblem.OrphanedMedia, media.PathOf(id))));
        foreach (var kind in (ManagedFileKind[])[ManagedFileKind.Video, ManagedFileKind.Canvas])
        {
            var sizes = kind == ManagedFileKind.Video
                ? library.AllVideos().ToDictionary(video => video.Id, video => video.Info.SizeBytes)
                : library.AllCanvases().ToDictionary(canvas => canvas.Id, canvas => canvas.Info.SizeBytes);
            findings.AddRange(sizes.Select(pair => (new FileInfo(videos.PathOf(kind, pair.Key)), Size: pair.Value))
                .Where(pair => !pair.Item1.Exists || pair.Item1.Length != pair.Size)
                .Select(pair => Untouched(IntegrityProblem.MissingVideo, pair.Item1.Name)));
            findings.AddRange(videos.List(kind).Where(id => !sizes.ContainsKey(id))
                .Select(id => Untouched(IntegrityProblem.OrphanedMedia, videos.PathOf(kind, id))));
        }

        findings.AddRange(FileInspector.Inspect(artwork, lyrics, library, photoId));
        return findings;
    }

    private static IntegrityFinding Untouched(IntegrityProblem problem, string path) =>
        new(problem, IntegrityAction.LeftUntouched, Path.GetFileName(path));
}
