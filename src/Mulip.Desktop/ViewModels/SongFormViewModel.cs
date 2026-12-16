using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary><paramref name="Id"/> boşsa "aynı adla yeni sanatçı oluştur" seçeneğidir.</summary>
public sealed record ArtistChoice(Guid? Id, string Label);

/// <summary>Formdaki kapak alanı. Seçilen dosya yalnız form kaydedilince kopyalanır.</summary>
public sealed partial class ImageFieldViewModel(
    ArtworkSource? current, string titleKey, IFilePicker files, LocalizationService localization) : ObservableObject
{
    public ArtworkSource? Shown => NewPath is null && !IsRemoved ? current : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shown), nameof(Text), nameof(CanRemove))]
    public partial string? NewPath { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shown), nameof(Text), nameof(CanRemove))]
    public partial bool IsRemoved { get; private set; }

    public bool CanRemove => NewPath is not null || (current is not null && !IsRemoved);

    public string Text => NewPath is { } path ? localization.Format("Image_New", Path.GetFileName(path))
        : IsRemoved ? localization["Image_Removed"]
        : localization[current is null ? "Image_None" : "Image_Current"];

    [RelayCommand]
    private async Task ChooseAsync()
    {
        if (await files.PickImageAsync(localization[titleKey]) is { } path)
        {
            (NewPath, IsRemoved) = (path, false);
        }
    }

    [RelayCommand]
    private void Remove() => (NewPath, IsRemoved) = (null, current is not null);
}

/// <summary>Şarkı ekleme ve güncelleme formu. Kurallar burada değil, <see cref="SongValidator"/> içindedir.</summary>
public sealed partial class SongFormViewModel : DialogViewModel
{
    private readonly LibraryData _library;
    private readonly LocalizationService _localization;
    private readonly Func<SongDraft, string?, Task<LibraryResult>> _save;

    /// <param name="edited">Boşsa yeni kayıt eklenir.</param>
    /// <param name="save">Kaydı yapan işlem: taslak ve varsa yeni kapak dosyası. Başarısız olursa form açık kalır.</param>
    public SongFormViewModel(
        LibraryData library, SongSummary? edited, ArtworkService artwork, IFilePicker files, LocalizationService localization,
        Func<SongDraft, string?, Task<LibraryResult>> save)
        : base(localization[edited is null ? "Form_AddTitle" : "Form_EditTitle"])
    {
        _library = library;
        _localization = localization;
        _save = save;

        ArtistNames = [.. library.Artists
            .Where(artist => artist.Id != Artist.Unknown.Id)
            .Select(artist => artist.Name)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase)];

        var index = LibraryIndex.Of(library);
        var artists = ProfileOptions.Artists(index, localization);
        var albums = ProfileOptions.Albums(index, localization);
        var song = edited?.Song;
        Guests = new(localization["Import_Guests"], artists,
            song is null ? [] : index.GuestsOf(song.Id).Select(guest => artists.First(option => option.Profile.Id == guest.Id)),
            localization, isMultiple: true);
        Album = new(localization["Import_Album"], albums,
            song is not null && index.AlbumOf(song.Id) is { } album ? [albums.First(option => option.Profile.Id == album.Id)] : [],
            localization, isMultiple: false);
        Genres = new(localization["Import_Genres"], ProfileOptions.Genres(index, localization),
            song is null ? [] : index.GenresOfSong(song.Id).Select(genre => ProfileOptions.ToOption(genre, localization)),
            localization, isMultiple: true);
        Image = new(ArtworkSource.From(artwork.Store, song?.ArtworkId), "Import_ChooseArtwork", files, localization);

        if (edited is not null)
        {
            SongTitle = edited.Song.Title;
            Duration = edited.Song.Duration.ToString();
            HasMusicFile = library.Media.Any(media => media.SongId == edited.Song.Id);
            ArtistName = edited.Artist.Id == Artist.Unknown.Id ? "" : edited.Artist.Name;
            SelectedArtist = ArtistChoices.FirstOrDefault(choice => choice.Id == edited.Artist.Id);
            ReleaseDate = edited.Song.ReleaseDate?.ToString() ?? "";
            Description = edited.Song.Description;
            Notes = edited.Song.Notes;
        }
    }

    public IReadOnlyList<string> ArtistNames { get; }

    public ProfilePickerViewModel Guests { get; }

    public ProfilePickerViewModel Album { get; }

    public ProfilePickerViewModel Genres { get; }

    public ImageFieldViewModel Image { get; }

    /// <summary>Süre müzik dosyasından geliyorsa elle değiştirilemez.</summary>
    public bool HasMusicFile { get; }

    [ObservableProperty]
    public partial string? SongTitle { get; set; } = "";

    [ObservableProperty]
    public partial string? ArtistName { get; set; } = "";

    [ObservableProperty]
    public partial string? Duration { get; set; } = "";

    [ObservableProperty]
    public partial string? ReleaseDate { get; set; } = "";

    [ObservableProperty]
    public partial string? Description { get; set; } = "";

    [ObservableProperty]
    public partial string? Notes { get; set; } = "";

    /// <summary>Yazılan adla kayıtlı sanatçılar; ad yeniyse boştur.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasArtistChoices))]
    public partial IReadOnlyList<ArtistChoice> ArtistChoices { get; private set; } = [];

    [ObservableProperty]
    public partial ArtistChoice? SelectedArtist { get; set; }

    public bool HasArtistChoices => ArtistChoices.Count > 0;

    [ObservableProperty]
    public partial string? TitleError { get; private set; }

    [ObservableProperty]
    public partial string? ArtistError { get; private set; }

    [ObservableProperty]
    public partial string? DurationError { get; private set; }

    [ObservableProperty]
    public partial string? ReleaseDateError { get; private set; }

    [ObservableProperty]
    public partial string? GeneralError { get; private set; }

    partial void OnArtistNameChanged(string? value)
    {
        var name = EnteredArtistName;
        var matches = LibraryQueries.FindArtistsByName(_library, name)
            .Where(artist => artist.Id != Artist.Unknown.Id)
            .ToList();

        ArtistChoices = matches.Count == 0
            ? []
            : [.. matches.Select(ToChoice), new ArtistChoice(null, _localization["Form_NewArtist"])];
        // Tek eşleşme kendiliğinden seçilir; birden çoksa seçim kullanıcıya bırakılır.
        SelectedArtist = matches.Count == 1 ? ArtistChoices[0] : null;
    }

    /// <summary>Korumalı profilin ekrandaki adı yazılırsa yeni bir sanatçı gibi işlenmez.</summary>
    private string? EnteredArtistName =>
        string.Equals(ArtistName?.Trim(), _localization["Artist_Unknown"], StringComparison.CurrentCultureIgnoreCase)
            ? null
            : ArtistName;

    [RelayCommand]
    private async Task SaveAsync()
    {
        PartialDate? date = PartialDate.TryParse(ReleaseDate, out var parsed) ? parsed : null;
        ReleaseDateError = date is null && !string.IsNullOrWhiteSpace(ReleaseDate) ? _localization["Error_InvalidDate"] : null;
        if (ReleaseDateError is not null)
        {
            return;
        }

        foreach (var picker in (ProfilePickerViewModel[])[Guests, Album, Genres])
        {
            picker.Commit();
        }

        var result = await _save(new SongDraft(SongTitle, EnteredArtistName, Duration)
        {
            ArtistId = SelectedArtist?.Id,
            CreateNewArtist = SelectedArtist is { Id: null },
            Details = new SongChanges
            {
                Guests = Guests.Profiles,
                Album = new(Album.Single),
                Genres = Genres.Profiles,
                ReleaseDate = new(date),
                Description = Description ?? "",
                Notes = Notes ?? "",
                Artwork = Image.IsRemoved ? new(null) : null,
            },
        }, Image.NewPath);

        TitleError = ErrorText(SongFieldError.TitleRequired);
        ArtistError = ErrorText(SongFieldError.ArtistChoiceRequired);
        DurationError = ErrorText(SongFieldError.DurationRequired) ?? ErrorText(SongFieldError.DurationInvalid);
        GeneralError = result.Succeeded ? null : _localization[$"Error_{result.Error}"];

        if (result.Succeeded)
        {
            Close(accepted: true);
        }

        string? ErrorText(SongFieldError error) =>
            result.FieldErrors.Contains(error) ? _localization[$"Field_{error}"] : null;
    }

    private ArtistChoice ToChoice(Artist artist)
    {
        var songCount = _library.SongArtists.Count(relation => relation.ArtistId == artist.Id);
        return new ArtistChoice(
            artist.Id, _localization.Format("Form_ArtistOption", artist.Name, songCount, artist.Id.ToString()[..8]));
    }
}
