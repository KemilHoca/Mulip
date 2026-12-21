using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>
/// Düzenlenen bir alan. Toplu düzenlemede yalnız kullanıcının işaretlediği alanlar değişir (Belge 01 §6.2).
/// </summary>
public sealed partial class ImportFieldViewModel : ObservableObject
{
    /// <param name="picker">Varsa değer yazı kutusundan değil listeden seçilir.</param>
    public ImportFieldViewModel(string label, string value, bool isSingle, ProfilePickerViewModel? picker = null)
    {
        Label = label;
        NeedsCheck = !isSingle;
        Value = value;
        Picker = picker;
        IsIncluded = isSingle;
        picker?.Changed += (_, _) => IsIncluded = true;
        picker?.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProfilePickerViewModel.Text) && !string.IsNullOrWhiteSpace(picker.Text))
            {
                IsIncluded = true;
            }
        };
    }

    public string Label { get; }

    public ProfilePickerViewModel? Picker { get; }

    public bool IsText => Picker is null;

    /// <summary>Tek şarkıda işaret gerekmez; bütün alanlar doğrudan düzenlenir.</summary>
    public bool NeedsCheck { get; }

    [ObservableProperty]
    public partial bool IsIncluded { get; set; }

    [ObservableProperty]
    public partial string? Value { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public string Text => (Value ?? "").Trim();

    /// <summary>Yazmaya başlamak, alanı değiştirmek istendiği anlamına gelir.</summary>
    partial void OnValueChanged(string? value) => IsIncluded = true;
}

/// <summary>Seçili ve onaylanmamış satırların bilgilerini tek tek veya topluca düzenler.</summary>
public sealed partial class ImportEditorViewModel : ObservableObject
{
    private readonly IReadOnlyList<ImportRowViewModel> _rows;
    private readonly ImportChoices _choices;
    private readonly LocalizationService _localization;
    private readonly IFilePicker _files;
    private readonly Action _applied;

    /// <param name="choices">Kütüphanedeki ve listedeki öteki dosyalardaki sanatçı, albüm ve türler.</param>
    public ImportEditorViewModel(
        IReadOnlyList<ImportRowViewModel> rows, ImportChoices choices, LocalizationService localization, IFilePicker files, Action applied)
    {
        _rows = rows;
        _choices = choices;
        _localization = localization;
        _files = files;
        _applied = applied;

        var first = rows[0].Fields;
        IsSingle = rows.Count == 1;
        Title = Field("Song_Title", first.Title);
        var artists = choices.Artists;
        PrimaryArtist = Choice("Song_Artist", artists, choices.ArtistsOf(first, [first.PrimaryArtist]), isMultiple: false);
        GuestArtists = Choice("Import_Guests", artists, choices.ArtistsOf(first, first.GuestArtists), isMultiple: true);
        Album = Choice("Import_Album", choices.Albums, choices.AlbumOf(first), isMultiple: false);
        DiscNumber = Field("Import_Disc", first.DiscNumber?.ToString() ?? "");
        TrackNumber = Field("Import_Track", first.TrackNumber?.ToString() ?? "");
        Genres = Choice("Import_Genres", choices.Genres, choices.GenresOf(first), isMultiple: true);
        ReleaseDate = Field("Import_ReleaseDate", first.ReleaseDate);
        Description = Field("Import_Description", first.Description);
        Notes = Field("Import_Notes", first.Notes);
        ArtworkPath = IsSingle ? first.ArtworkPath : null;

        // Başlık ve parça numarası şarkıya özeldir; toplu düzenlemede hiç gösterilmez.
        Fields = IsSingle
            ? [Title, PrimaryArtist, GuestArtists, Album, DiscNumber, TrackNumber, Genres, ReleaseDate, Description, Notes]
            : [PrimaryArtist, GuestArtists, Album, DiscNumber, Genres, ReleaseDate, Description, Notes];
        foreach (var field in Fields)
        {
            field.PropertyChanged += (_, _) => OnPropertyChanged(nameof(EffectText));
        }
    }

    public bool IsSingle { get; }

    public string Heading => IsSingle ? _rows[0].FileName : _localization.Format("Import_EditMany", _rows.Count);

    public IReadOnlyList<ImportFieldViewModel> Fields { get; }

    /// <summary>Uygulamadan önce neyin değişeceğini söyler.</summary>
    public string EffectText
    {
        get
        {
            var changed = Fields.Where(item => item.IsIncluded).Select(item => item.Label).ToList();
            if (ArtworkPath is not null)
            {
                changed.Add(_localization["Import_Artwork"]);
            }

            return IsSingle ? ""
                : changed.Count == 0 ? _localization["Import_EffectNone"]
                : _localization.Format("Import_Effect", _rows.Count, string.Join(", ", changed));
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArtworkText), nameof(EffectText))]
    public partial string? ArtworkPath { get; private set; }

    public string ArtworkText => ArtworkPath is { } path ? Path.GetFileName(path) : _localization["Import_ArtworkEmbedded"];

    private ImportFieldViewModel Title { get; }

    private ImportFieldViewModel PrimaryArtist { get; }

    private ImportFieldViewModel GuestArtists { get; }

    private ImportFieldViewModel Album { get; }

    private ImportFieldViewModel DiscNumber { get; }

    private ImportFieldViewModel TrackNumber { get; }

    private ImportFieldViewModel Genres { get; }

    private ImportFieldViewModel ReleaseDate { get; }

    private ImportFieldViewModel Description { get; }

    private ImportFieldViewModel Notes { get; }

    [RelayCommand]
    private async Task ChooseArtworkAsync()
    {
        if (await _files.PickImageAsync(_localization["Import_ChooseArtwork"]) is { } path)
        {
            ArtworkPath = path;
        }
    }

    [RelayCommand]
    private void Apply()
    {
        foreach (var field in Fields.Where(field => field.IsIncluded))
        {
            field.Picker?.Commit();
        }

        Title.Error = IsSingle && Title.Text.Length == 0 ? _localization["Field_TitleRequired"] : null;
        ReleaseDate.Error = ReleaseDate.IsIncluded && ReleaseDate.Text.Length > 0 && !PartialDate.TryParse(ReleaseDate.Text, out _)
            ? _localization["Import_InvalidDate"]
            : null;
        foreach (var number in new[] { DiscNumber, TrackNumber })
        {
            number.Error = number.IsIncluded && number.Text.Length > 0 && ParseNumber(number) is null
                ? _localization["Import_InvalidNumber"]
                : null;
        }

        if (Fields.Any(field => field.Error is not null))
        {
            return;
        }

        foreach (var row in _rows)
        {
            row.Fields = Edit(row.Fields);
        }

        _applied();
    }

    private ImportFields Edit(ImportFields fields)
    {
        var album = Album.Picker!.Single;
        var artists = NamesOf(PrimaryArtist).Concat(NamesOf(GuestArtists)).ToHashSet();
        return fields with
        {
            Title = IsSingle ? Title.Text : fields.Title,
            PrimaryArtist = PrimaryArtist.IsIncluded ? PrimaryArtist.Picker!.Single?.Name ?? "" : fields.PrimaryArtist,
            GuestArtists = GuestArtists.IsIncluded ? NamesOf(GuestArtists) : fields.GuestArtists,
            ChosenArtists = PrimaryArtist.Picker!.Profiles.Concat(GuestArtists.Picker!.Profiles)
                .Where(artist => artist.Id is not null)
                .Select(artist => KeyValuePair.Create(artist.Name, artist.Id!.Value))
                .Concat(fields.ChosenArtists.Where(chosen => !artists.Contains(chosen.Key)))
                .DistinctBy(chosen => chosen.Key)
                .ToDictionary(),
            Album = Album.IsIncluded ? album?.Name ?? "" : fields.Album,
            AlbumId = Album.IsIncluded ? album?.Id : fields.AlbumId,
            AlbumKey = Album.IsIncluded ? AlbumKeyOf(album, fields) : fields.AlbumKey,
            DiscNumber = DiscNumber.IsIncluded ? ParseNumber(DiscNumber) : fields.DiscNumber,
            TrackNumber = IsSingle ? ParseNumber(TrackNumber) : fields.TrackNumber,
            Genres = Genres.IsIncluded ? NamesOf(Genres) : fields.Genres,
            ReleaseDate = ReleaseDate.IsIncluded ? ReleaseDate.Text : fields.ReleaseDate,
            Description = Description.IsIncluded ? Description.Text : fields.Description,
            Notes = Notes.IsIncluded ? Notes.Text : fields.Notes,
            ArtworkPath = ArtworkPath ?? fields.ArtworkPath,
        };
    }

    private ImportFieldViewModel Field(string labelKey, string value) =>
        new(_localization[labelKey], IsSingle ? value : "", IsSingle);

    private ImportFieldViewModel Choice(
        string labelKey, IReadOnlyList<ProfileOption> options, IEnumerable<ProfileOption> selected, bool isMultiple) =>
        new(_localization[labelKey], "", IsSingle,
            new(_localization[labelKey], options, IsSingle ? selected : [], _localization, isMultiple));

    /// <summary>
    /// Kullanıcı birkaç şarkıya aynı albümü verdiyse farklı klasörlerde olsalar da tek albümdür; listedeki başka bir dosyanın
    /// albümünü seçtiyse onunla birleşir.
    /// </summary>
    private string AlbumKeyOf(ProfileRef? album, ImportFields fields) =>
        album is null ? ""
        : album.Id is { } id ? id.ToString()
        : IsSingle && album.Name == fields.Album && fields.AlbumId is null ? fields.AlbumKey
        : _choices.AlbumKeyOf(album.Name);

    private static List<string> NamesOf(ImportFieldViewModel field) => [.. field.Picker!.Profiles.Select(profile => profile.Name).Distinct()];

    private static int? ParseNumber(ImportFieldViewModel field) =>
        int.TryParse(field.Text, out var number) && number is > 0 and < 10000 ? number : null;
}
