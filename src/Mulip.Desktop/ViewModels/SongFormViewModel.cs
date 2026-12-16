using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary><paramref name="Id"/> boşsa "aynı adla yeni sanatçı oluştur" seçeneğidir.</summary>
public sealed record ArtistChoice(Guid? Id, string Label);

/// <summary>Şarkı ekleme ve güncelleme formu. Kurallar burada değil, <see cref="SongValidator"/> içindedir.</summary>
public sealed partial class SongFormViewModel : DialogViewModel
{
    private readonly LibraryData _library;
    private readonly LocalizationService _localization;
    private readonly Func<SongDraft, Task<LibraryResult>> _save;

    /// <param name="edited">Boşsa yeni kayıt eklenir.</param>
    /// <param name="save">Kaydı yapan işlem; başarısız olursa form açık kalır.</param>
    public SongFormViewModel(
        LibraryData library, SongSummary? edited, LocalizationService localization, Func<SongDraft, Task<LibraryResult>> save)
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

        if (edited is not null)
        {
            SongTitle = edited.Song.Title;
            Duration = edited.Song.Duration.ToString();
            HasMusicFile = library.Media.Any(media => media.SongId == edited.Song.Id);
            ArtistName = edited.Artist.Id == Artist.Unknown.Id ? "" : edited.Artist.Name;
            SelectedArtist = ArtistChoices.FirstOrDefault(choice => choice.Id == edited.Artist.Id);
        }
    }

    public IReadOnlyList<string> ArtistNames { get; }

    /// <summary>Süre müzik dosyasından geliyorsa elle değiştirilemez.</summary>
    public bool HasMusicFile { get; }

    [ObservableProperty]
    public partial string? SongTitle { get; set; } = "";

    [ObservableProperty]
    public partial string? ArtistName { get; set; } = "";

    [ObservableProperty]
    public partial string? Duration { get; set; } = "";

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
        var result = await _save(new SongDraft(SongTitle, EnteredArtistName, Duration)
        {
            ArtistId = SelectedArtist?.Id,
            CreateNewArtist = SelectedArtist is { Id: null },
        });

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
