using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Yeni veya var olan albüm ya da çalma listesi.</summary>
public sealed partial class CollectionFormViewModel : DialogViewModel
{
    private readonly LocalizationService _localization;
    private readonly Func<CollectionDraft, string?, Task<LibraryResult>> _save;

    /// <param name="existing">Düzenlenen kaydın adı, açıklaması ve kapağı; boşsa yeni kayıt.</param>
    public CollectionFormViewModel(
        AppPage kind, (string Name, string Description, Guid? ArtworkId)? existing, ArtworkService artwork, IFilePicker files,
        LocalizationService localization, Func<CollectionDraft, string?, Task<LibraryResult>> save)
        : base(localization[$"Form_{(existing is null ? "New" : "Edit")}{kind}"])
    {
        _localization = localization;
        _save = save;
        Name = existing?.Name ?? "";
        Description = existing?.Description ?? "";
        Image = new(ArtworkSource.From(artwork.Store, existing?.ArtworkId), "Import_ChooseArtwork", files, localization);
    }

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial string? Description { get; set; }

    public ImageFieldViewModel Image { get; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var result = await _save(
            new CollectionDraft(Name) { Description = Description ?? "", Artwork = Image.IsRemoved ? new(null) : null }, Image.NewPath);
        Error = result.Succeeded ? null : _localization[$"Error_{result.Error}"];
        if (result.Succeeded)
        {
            Close(accepted: true);
        }
    }
}

/// <summary>Sanatçı profili formu. Fotoğraf ve galeri sanatçı sayfasında yönetilir.</summary>
public sealed partial class ArtistFormViewModel : DialogViewModel
{
    private readonly LocalizationService _localization;
    private readonly Func<ArtistDraft, Task<LibraryResult>> _save;

    public ArtistFormViewModel(
        LibraryData library, Artist? existing, LocalizationService localization, Func<ArtistDraft, Task<LibraryResult>> save)
        : base(localization[existing is null ? "Form_NewArtistTitle" : "Form_EditArtist"])
    {
        _localization = localization;
        _save = save;
        var index = LibraryIndex.Of(library);
        Name = existing?.Name ?? "";
        Biography = existing?.Biography ?? "";
        BornOrFormedOn = existing?.BornOrFormedOn?.ToString() ?? "";
        Notes = existing?.Notes ?? "";
        Genres = new(localization["Import_Genres"], ProfileOptions.Genres(index, localization),
            existing is null ? [] : index.GenresOfArtist(existing.Id).Select(genre => ProfileOptions.ToOption(genre, localization)),
            localization, isMultiple: true);

        // Ülkenin kimliği UUID değil ISO kodudur; seçicide kod, adın yanında taşınır.
        Countries = [new("", localization["Artist_NoCountry"]), .. CountryNames.All(localization.Language).Select(country => new Choice<string>(country.Code, country.Name))];
        Country = Countries.FirstOrDefault(choice => choice.Value == existing?.CountryCode) ?? Countries[0];
    }

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial string? Biography { get; set; }

    [ObservableProperty]
    public partial string? BornOrFormedOn { get; set; }

    [ObservableProperty]
    public partial string? Notes { get; set; }

    public ProfilePickerViewModel Genres { get; }

    public IReadOnlyList<Choice<string>> Countries { get; }

    [ObservableProperty]
    public partial Choice<string>? Country { get; set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private async Task SaveAsync()
    {
        Genres.Commit();
        var result = await _save(new ArtistDraft(Name)
        {
            Biography = Biography ?? "",
            BornOrFormedOn = BornOrFormedOn ?? "",
            CountryCode = Country?.Value,
            Notes = Notes ?? "",
            Genres = Genres.Profiles,
        });
        Error = result.Succeeded ? null : _localization[$"Error_{result.Error}"];
        if (result.Succeeded)
        {
            Close(accepted: true);
        }
    }
}

/// <summary>Toplu düzenlemede bir alan; yalnız işaretliyse uygulanır.</summary>
public sealed partial class BulkFieldViewModel : ObservableObject
{
    public BulkFieldViewModel(string label, ProfilePickerViewModel? picker = null)
    {
        Label = label;
        Picker = picker;
        if (picker is not null)
        {
            // Seçim yapmak, alanı değiştirmek istendiği anlamına gelir.
            picker.Changed += (_, _) =>
            {
                IsIncluded = true;
                OnPropertyChanged(nameof(Text));
            };
        }
    }

    public string Label { get; }

    public ProfilePickerViewModel? Picker { get; }

    public bool IsText => Picker is null;

    [ObservableProperty]
    public partial bool IsIncluded { get; set; }

    [ObservableProperty]
    public partial string? Text { get; set; } = "";

    public string Summary => (Picker is null ? Text?.Trim() : string.Join(", ", Picker.Selected.Select(option => option.Label))) ?? "";

    partial void OnTextChanged(string? value) => IsIncluded = true;
}

/// <summary>Birden çok şarkıyı birlikte düzenler. İşaretlenmeyen alanlar hiçbir şarkıda değişmez (Belge 01 §6.2).</summary>
public sealed partial class BulkEditViewModel : DialogViewModel
{
    private readonly int _count;
    private readonly LocalizationService _localization;
    private readonly Func<SongChanges, Task<LibraryResult>> _save;
    private readonly BulkFieldViewModel _artist;
    private readonly BulkFieldViewModel _guests;
    private readonly BulkFieldViewModel _album;
    private readonly BulkFieldViewModel _genres;
    private readonly BulkFieldViewModel _date;
    private readonly BulkFieldViewModel _description;
    private readonly BulkFieldViewModel _notes;

    public BulkEditViewModel(
        LibraryData library, IReadOnlyList<Guid> songIds, LocalizationService localization, Func<SongChanges, Task<LibraryResult>> save)
        : base(localization.Format("Import_EditMany", songIds.Count))
    {
        _count = songIds.Count;
        _localization = localization;
        _save = save;
        var index = LibraryIndex.Of(library);
        var artists = ProfileOptions.Artists(index, localization);
        _artist = Pick("Song_Artist", artists, isMultiple: false);
        _guests = Pick("Import_Guests", artists, isMultiple: true);
        _album = Pick("Import_Album", ProfileOptions.Albums(index, localization), isMultiple: false);
        _genres = Pick("Import_Genres", ProfileOptions.Genres(index, localization), isMultiple: true);
        _date = new(localization["Import_ReleaseDate"]);
        _description = new(localization["Import_Description"]);
        _notes = new(localization["Import_Notes"]);
        Fields = [_artist, _guests, _album, _genres, _date, _description, _notes];
        foreach (var field in Fields)
        {
            field.PropertyChanged += (_, _) => Refresh();
        }

        BulkFieldViewModel Pick(string key, IReadOnlyList<ProfileOption> options, bool isMultiple) =>
            new(localization[key], new(localization[key], options, [], localization, isMultiple));
    }

    public IReadOnlyList<BulkFieldViewModel> Fields { get; }

    public IReadOnlyList<Choice<bool?>> FavoriteChoices =>
    [
        new(null, _localization["Bulk_FavoriteKeep"]), new(true, _localization["Favorite_Add"]), new(false, _localization["Favorite_Remove"]),
    ];

    [ObservableProperty]
    public partial int FavoriteIndex { get; set; }

    /// <summary>Uygulamadan önce neyin değişeceğini söyler.</summary>
    public string EffectText
    {
        get
        {
            var changes = Fields.Where(item => item.IsIncluded)
                .Select(item => $"{item.Label} → {(item.Summary.Length > 0 ? item.Summary : _localization["Bulk_Clear"])}")
                .ToList();
            if (FavoriteIndex > 0)
            {
                changes.Add(FavoriteChoices[FavoriteIndex].Label);
            }

            return changes.Count == 0
                ? _localization["Bulk_Nothing"]
                : _localization.Format("Bulk_Effect", _count, string.Join("\n", changes.Select(change => $"• {change}")));
        }
    }

    public bool CanSave => FavoriteIndex > 0 || Fields.Any(item => item.IsIncluded);

    [ObservableProperty]
    public partial string? Error { get; private set; }

    partial void OnFavoriteIndexChanged(int value) => Refresh();

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        foreach (var field in Fields)
        {
            field.Picker?.Commit();
        }

        PartialDate? date = PartialDate.TryParse(_date.Text, out var parsed) ? parsed : null;
        if (_date.IsIncluded && date is null && !string.IsNullOrWhiteSpace(_date.Text))
        {
            Error = _localization["Error_InvalidDate"];
            return;
        }

        var result = await _save(new SongChanges
        {
            PrimaryArtist = _artist.IsIncluded ? _artist.Picker!.Single ?? new(Artist.Unknown.Id, "") : null,
            Guests = _guests.IsIncluded ? _guests.Picker!.Profiles : null,
            Album = _album.IsIncluded ? new(_album.Picker!.Single) : null,
            Genres = _genres.IsIncluded ? _genres.Picker!.Profiles : null,
            ReleaseDate = _date.IsIncluded ? new(date) : null,
            Description = _description.IsIncluded ? _description.Text ?? "" : null,
            Notes = _notes.IsIncluded ? _notes.Text ?? "" : null,
            IsFavorite = FavoriteChoices[FavoriteIndex].Value,
        });
        Error = result.Succeeded ? null : _localization[$"Error_{result.Error}"];
        if (result.Succeeded)
        {
            Close(accepted: true);
        }
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(EffectText));
        SaveCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>Galeri görüntüleyici: önceki ve sonraki görsel.</summary>
public sealed partial class ImageViewerViewModel(
    IReadOnlyList<ArtworkSource> images, int index, string title) : DialogViewModel(title)
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Current), nameof(PositionText))]
    public partial int Index { get; private set; } = index;

    public ArtworkSource Current => images[Index];

    public string PositionText => $"{Index + 1} / {images.Count}";

    public bool HasMany => images.Count > 1;

    [RelayCommand]
    private void Previous() => Index = (Index + images.Count - 1) % images.Count;

    [RelayCommand]
    private void Next() => Index = (Index + 1) % images.Count;
}
