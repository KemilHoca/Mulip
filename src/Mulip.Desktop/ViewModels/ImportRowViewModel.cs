using CommunityToolkit.Mvvm.ComponentModel;
using Mulip.Application.Import;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Ön izlemedeki bir dosya. Onaylanınca bilgileri kilitlenir; onay kaldırılınca yeniden düzenlenir.</summary>
public sealed partial class ImportRowViewModel(ImportCandidate candidate, LocalizationService localization) : ObservableObject
{
    public ImportCandidate Candidate { get; } = candidate;

    public string FileName { get; } = Path.GetFileName(candidate.Item.SourcePath);

    /// <summary>Ekran okuyucu satırı bu adla okur.</summary>
    public override string ToString() => FileName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Artist), nameof(Album))]
    public partial ImportFields Fields { get; set; } = candidate.Item.Fields;

    [ObservableProperty]
    public partial bool IsApproved { get; set; }

    /// <summary>Aynı adla birden çok sanatçı kayıtlıysa hangisine bağlanacağını bildirir.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarning))]
    public partial string? Warning { get; set; }

    public bool HasWarning => Warning is not null;

    public string Title => Fields.Title;

    public string Artist => Fields switch
    {
        { PrimaryArtist.Length: 0 } => localization["Artist_Unknown"],
        { GuestArtists.Count: > 0 } => $"{Fields.PrimaryArtist}, {string.Join(", ", Fields.GuestArtists)}",
        _ => Fields.PrimaryArtist,
    };

    public string Album => Fields.Album.Length > 0 ? Fields.Album : localization["Import_Single"];

    public string Duration { get; } = candidate.Metadata.Duration.ToString(
        candidate.Metadata.Duration.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");

    /// <summary>Sesi alınacak videoda dosya türü de yazar.</summary>
    public string Format { get; } = ImportScanner.IsVideo(candidate.Item.SourcePath)
        ? $"Video, {AudioText.Codec(candidate.Metadata.Audio.Codec)}"
        : AudioText.Codec(candidate.Metadata.Audio.Codec);

    public void RefreshTexts() => OnPropertyChanged(string.Empty);

    public ImportCandidate ToApproved() => Candidate with { Item = Candidate.Item with { Fields = Fields } };
}
