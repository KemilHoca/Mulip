using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>
/// İçe aktarırken seçilebilecek sanatçı, albüm ve türler: önce kütüphanedekiler, sonra ön izlemedeki dosyalardan gelen yeni adlar.
/// </summary>
public sealed class ImportChoices
{
    private readonly LibraryData _library;
    private readonly LocalizationService _localization;
    private readonly IReadOnlyList<ImportFields> _files;

    public ImportChoices(LibraryData library, IEnumerable<ImportRowViewModel> rows, LocalizationService localization)
    {
        _library = library;
        _localization = localization;
        _files = [.. rows.Select(row => row.Fields)];

        var index = LibraryIndex.Of(library);
        Artists = WithNew(ProfileOptions.Artists(index, localization), _files.SelectMany(file => file.GuestArtists.Prepend(file.PrimaryArtist)));
        Albums = WithNew(ProfileOptions.Albums(index, localization), _files.Select(file => file.Album));
        Genres = WithNew(
            ProfileOptions.Genres(index, localization),
            _files.SelectMany(file => file.Genres).Where(name => LibraryQueries.MatchGenre(library.Genres, name) is null));
    }

    public IReadOnlyList<ProfileOption> Artists { get; }

    public IReadOnlyList<ProfileOption> Albums { get; }

    public IReadOnlyList<ProfileOption> Genres { get; }

    /// <summary>Aynı adlı birden çok sanatçı varsa ve kullanıcı seçmediyse yalnız ad gösterilir; seçim ona bırakılır.</summary>
    public IEnumerable<ProfileOption> ArtistsOf(ImportFields fields, IEnumerable<string> names) =>
        names.Where(name => name.Length > 0).Select(name =>
        {
            if (fields.ChosenArtists.TryGetValue(name, out var id) && Artists.FirstOrDefault(option => option.Profile.Id == id) is { } chosen)
            {
                return chosen;
            }

            var known = Artists.Where(option => IsSame(option.Profile.Name, name)).Take(2).ToList();
            return known.Count == 1 ? known[0] : New(name);
        }).Distinct();

    /// <summary>Kütüphanede aynı adlı albüm olması yetmez; aynı albüm olduğuna aktarma sırasında sanatçıya bakılarak karar verilir.</summary>
    public IEnumerable<ProfileOption> AlbumOf(ImportFields fields) =>
        fields.Album.Length == 0 ? []
        : [Albums.FirstOrDefault(option => fields.AlbumId is { } id && option.Profile.Id == id) ?? New(fields.Album)];

    public IEnumerable<ProfileOption> GenresOf(ImportFields fields) =>
        fields.Genres.Select(name => LibraryQueries.MatchGenre(_library.Genres, name) is { } genre
            ? ProfileOptions.ToOption(genre, _localization)
            : New(name)).Distinct();

    /// <summary>Listede bu albüme ait bir dosya varsa onun anahtarı; böylece ikisi aynı albüme girer.</summary>
    public string AlbumKeyOf(string album) =>
        _files.FirstOrDefault(file => file.AlbumId is null && IsSame(file.Album, album))?.AlbumKey ?? "";

    private static List<ProfileOption> WithNew(IReadOnlyList<ProfileOption> known, IEnumerable<string> names)
    {
        var seen = known.Select(option => option.Profile.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        return [.. known, .. names.Where(name => name.Length > 0 && seen.Add(name)).Order(StringComparer.CurrentCultureIgnoreCase).Select(New)];
    }

    private static ProfileOption New(string name) => new(new ProfileRef(null, name), name);

    private static bool IsSame(string first, string second) => string.Equals(first, second, StringComparison.CurrentCultureIgnoreCase);
}
