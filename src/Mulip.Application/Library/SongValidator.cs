using Mulip.Core.Library;

namespace Mulip.Application.Library;

public enum SongFieldError
{
    TitleRequired,
    DurationRequired,
    DurationInvalid,
    ArtistChoiceRequired,
}

public static class SongValidator
{
    public static IReadOnlyList<SongFieldError> Validate(SongDraft draft, LibraryData library)
    {
        var errors = new List<SongFieldError>();

        if (string.IsNullOrWhiteSpace(draft.Title))
        {
            errors.Add(SongFieldError.TitleRequired);
        }

        if (string.IsNullOrWhiteSpace(draft.Duration))
        {
            errors.Add(SongFieldError.DurationRequired);
        }
        else if (!SongDuration.TryParse(draft.Duration, out _))
        {
            errors.Add(SongFieldError.DurationInvalid);
        }

        // Aynı adda birden çok sanatçı varsa hangisi olduğu tahmin edilmez, kullanıcıya sorulur.
        if (!draft.CreateNewArtist)
        {
            var candidates = LibraryQueries.FindArtistsByName(library, draft.ArtistName);
            var isChoiceValid = draft.ArtistId is { } id && candidates.Any(artist => artist.Id == id);
            if (draft.ArtistId is null ? candidates.Count > 1 : !isChoiceValid)
            {
                errors.Add(SongFieldError.ArtistChoiceRequired);
            }
        }

        return errors;
    }
}
