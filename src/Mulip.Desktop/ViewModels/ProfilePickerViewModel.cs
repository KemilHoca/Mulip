using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Seçilebilen kayıt. <paramref name="Label"/> aynı adlı iki kaydı ayırt edecek bilgiyi de taşır.</summary>
public sealed record ProfileOption(ProfileRef Profile, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// Sanatçı, albüm, tür veya ülke seçici: yazdıkça önerir, seçilenleri etiket olarak gösterir. Listede olmayan ad,
/// izin verilirse yeni kayıt olarak eklenir.
/// </summary>
public sealed partial class ProfilePickerViewModel : ObservableObject
{
    private const int MaxSuggestions = 30;

    private readonly IReadOnlyList<ProfileOption> _options;
    private readonly LocalizationService _localization;

    /// <param name="isMultiple">Değilse yeni seçim eskisinin yerine geçer.</param>
    public ProfilePickerViewModel(
        string label, IReadOnlyList<ProfileOption> options, IEnumerable<ProfileOption> selected, LocalizationService localization,
        bool isMultiple, bool allowsNew = true)
    {
        Label = label;
        _options = options;
        _localization = localization;
        IsMultiple = isMultiple;
        AllowsNew = allowsNew;
        Selected = [.. selected];
        Selected.CollectionChanged += (_, _) =>
        {
            IsChanged = true;
            OnPropertyChanged(nameof(HasSelection));
            Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    public event EventHandler? Changed;

    public string Label { get; }

    public bool IsMultiple { get; }

    public bool AllowsNew { get; }

    public ObservableCollection<ProfileOption> Selected { get; }

    public bool HasSelection => Selected.Count > 0;

    /// <summary>Kullanıcı bir şey ekledi veya çıkardı.</summary>
    public bool IsChanged { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Suggestions), nameof(HasSuggestions))]
    public partial string? Text { get; set; } = "";

    /// <summary>Hiçbir şey yazılmadan bütün liste gösterilir (kutunun yanındaki ok).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Suggestions), nameof(HasSuggestions))]
    public partial bool ShowsAll { get; set; }

    public bool HasOptions => _options.Count > 0;

    /// <summary>Yazılan metne uyan kayıtlar; sonda gerekiyorsa "yeni oluştur" seçeneği.</summary>
    public IReadOnlyList<ProfileOption> Suggestions
    {
        get
        {
            var text = (Text ?? "").Trim();
            if (text.Length == 0)
            {
                return ShowsAll ? [.. _options.Where(option => !Selected.Contains(option))] : [];
            }

            var matches = _options
                .Where(option => LibraryQueries.NameContains(option.Label, text) && !Selected.Contains(option))
                .OrderByDescending(option => Application.Library.SearchText.Fold(option.Profile.Name)
                    .StartsWith(Application.Library.SearchText.Fold(text), StringComparison.Ordinal))
                .Take(MaxSuggestions);
            var isKnown = _options.Concat(Selected).Any(option =>
                string.Equals(option.Profile.Name, text, StringComparison.CurrentCultureIgnoreCase));
            return AllowsNew && !isKnown
                ? [.. matches, new(new ProfileRef(null, text), _localization.Format("Picker_New", text))]
                : [.. matches];
        }
    }

    public bool HasSuggestions => Suggestions.Count > 0;

    public IReadOnlyList<ProfileRef> Profiles => [.. Selected.Select(option => option.Profile)];

    public ProfileRef? Single => Selected.Count > 0 ? Selected[0].Profile : null;

    [RelayCommand]
    private void Pick(ProfileOption option)
    {
        if (!IsMultiple)
        {
            Selected.Clear();
        }

        Selected.Add(option.Profile.Id is null ? option with { Label = option.Profile.Name } : option);
        Text = "";
        ShowsAll = false;
    }

    [RelayCommand]
    private void Remove(ProfileOption option) => Selected.Remove(option);

    /// <summary>Enter: ilk öneriyi seçer.</summary>
    [RelayCommand]
    private void PickFirst()
    {
        if (HasSuggestions)
        {
            Pick(Suggestions[0]);
        }
    }

    /// <summary>Kutuda seçilmeden bırakılan metin kaybolmaz: tam eşleşen kayıt veya yeni ad olarak eklenir.</summary>
    public void Commit()
    {
        var text = (Text ?? "").Trim();
        if (text.Length == 0)
        {
            return;
        }

        var exact = Suggestions.FirstOrDefault(option =>
            string.Equals(option.Profile.Name, text, StringComparison.CurrentCultureIgnoreCase));
        if (exact is not null)
        {
            Pick(exact);
        }
    }
}

/// <summary>Seçicilere kütüphanedeki kayıtları hazırlar.</summary>
internal static class ProfileOptions
{
    public static IReadOnlyList<ProfileOption> Artists(LibraryIndex index, LocalizationService localization, bool includesUnknown = false) =>
        Distinguish(index.Artists.Values
            .Where(artist => includesUnknown || artist.Id != Core.Library.Artist.Unknown.Id)
            .Select(artist => (artist.Id, Name: localization.NameOf(artist), Count: index.SongsOfArtist(artist.Id).Count())), localization);

    public static IReadOnlyList<ProfileOption> Albums(LibraryIndex index, LocalizationService localization) =>
        Distinguish(index.Albums.Values.Select(album => (album.Id, Name: album.Title, Count: index.TracksOfAlbum(album.Id).Count())), localization);

    public static IReadOnlyList<ProfileOption> Genres(LibraryIndex index, LocalizationService localization) =>
        [.. index.Genres.Values.Select(genre => ToOption(genre, localization)).OrderBy(option => option.Label, StringComparer.CurrentCultureIgnoreCase)];

    public static ProfileOption ToOption(Core.Library.Genre genre, LocalizationService localization) =>
        new(new ProfileRef(genre.Id, localization.NameOf(genre)), localization.NameOf(genre));

    /// <summary>Aynı adlı kayıtlar şarkı sayısı ve kimliğin başıyla ayırt edilir.</summary>
    private static IReadOnlyList<ProfileOption> Distinguish(IEnumerable<(Guid Id, string Name, int Count)> items, LocalizationService localization)
    {
        var all = items.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var repeated = all.GroupBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        return [.. all.Select(item => new ProfileOption(
            new ProfileRef(item.Id, item.Name),
            repeated.Contains(item.Name)
                ? localization.Format("Form_ArtistOption", item.Name, item.Count, item.Id.ToString()[..8])
                : item.Name))];
    }
}
