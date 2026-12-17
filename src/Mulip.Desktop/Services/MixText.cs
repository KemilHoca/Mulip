using Mulip.Application.Library;
using Mulip.Application.Mix;

namespace Mulip.Desktop.Services;

/// <summary>Önerinin nedenini ekrandaki dille yazar.</summary>
public static class MixText
{
    public static string Describe(this MixReason reason, LocalizationService localization, LibraryIndex index)
    {
        var subject = reason.SubjectId is not { } id ? null
            : index.Genres.TryGetValue(id, out var genre) ? localization.NameOf(genre)
            : index.Artists.TryGetValue(id, out var artist) ? localization.NameOf(artist)
            : null;

        // Konusu kütüphaneden silinmiş neden genel bir cümleye döner.
        return subject is null && reason.Kind is (MixReasonKind.LovedGenre or MixReasonKind.LovedArtist or MixReasonKind.RelatedGenre)
            ? localization["Mix_ReasonGoodFlow"]
            : localization.Format($"Mix_Reason{reason.Kind}", subject ?? "");
    }
}
