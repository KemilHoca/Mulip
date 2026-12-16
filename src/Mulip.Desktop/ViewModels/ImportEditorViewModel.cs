using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Import;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>
/// Düzenlenen bir alan. Toplu düzenlemede yalnız kullanıcının işaretlediği alanlar değişir (Belge 01 §6.2).
/// </summary>
public sealed partial class ImportFieldViewModel(string label, string value, bool isIncluded, bool isSingle) : ObservableObject
{
    public string Label { get; } = label;

    /// <summary>Tek şarkıda işaret gerekmez; bütün alanlar doğrudan düzenlenir.</summary>
    public bool NeedsCheck { get; } = !isSingle;

    [ObservableProperty]
    public partial bool IsIncluded { get; set; } = isIncluded;

    [ObservableProperty]
    public partial string? Value { get; set; } = value;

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
    private readonly LocalizationService _localization;
    private readonly IFilePicker _files;
    private readonly Action _applied;

    public ImportEditorViewModel(
        IReadOnlyList<ImportRowViewModel> rows, LocalizationService localization, IFilePicker files, Action applied)
    {
        _rows = rows;
        _localization = localization;
        _files = files;
        _applied = applied;

        var first = rows[0].Fields;
        IsSingle = rows.Count == 1;
        Title = Field("Song_Title", first.Title);
        PrimaryArtist = Field("Song_Artist", first.PrimaryArtist);
        GuestArtists = Field("Import_Guests", string.Join("; ", first.GuestArtists));
        Album = Field("Import_Album", first.Album);
        DiscNumber = Field("Import_Disc", first.DiscNumber?.ToString() ?? "");
        TrackNumber = Field("Import_Track", first.TrackNumber?.ToString() ?? "");
        Genres = Field("Import_Genres", string.Join("; ", first.Genres));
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
        var albumChanged = Album.IsIncluded && !string.Equals(Album.Text, fields.Album, StringComparison.Ordinal);
        return fields with
        {
            Title = IsSingle ? Title.Text : fields.Title,
            PrimaryArtist = PrimaryArtist.IsIncluded ? PrimaryArtist.Text : fields.PrimaryArtist,
            GuestArtists = GuestArtists.IsIncluded ? Split(GuestArtists) : fields.GuestArtists,
            Album = Album.IsIncluded ? Album.Text : fields.Album,

            // Kullanıcı birkaç şarkıya aynı albümü yazdıysa farklı klasörlerde olsalar da tek albümdür.
            AlbumKey = albumChanged ? "" : fields.AlbumKey,
            DiscNumber = DiscNumber.IsIncluded ? ParseNumber(DiscNumber) : fields.DiscNumber,
            TrackNumber = IsSingle ? ParseNumber(TrackNumber) : fields.TrackNumber,
            Genres = Genres.IsIncluded ? Split(Genres) : fields.Genres,
            ReleaseDate = ReleaseDate.IsIncluded ? ReleaseDate.Text : fields.ReleaseDate,
            Description = Description.IsIncluded ? Description.Text : fields.Description,
            Notes = Notes.IsIncluded ? Notes.Text : fields.Notes,
            ArtworkPath = ArtworkPath ?? fields.ArtworkPath,
        };
    }

    private ImportFieldViewModel Field(string labelKey, string value) =>
        new(_localization[labelKey], IsSingle ? value : "", isIncluded: IsSingle, IsSingle);

    private static List<string> Split(ImportFieldViewModel field) =>
        [.. field.Text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct()];

    private static int? ParseNumber(ImportFieldViewModel field) =>
        int.TryParse(field.Text, out var number) && number is > 0 and < 10000 ? number : null;
}
