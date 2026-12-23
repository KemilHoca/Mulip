using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Export;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Müziği dışa aktarma kutusu: biçim, yer, ilerleme ve iptal.</summary>
public sealed partial class MusicExportViewModel : DialogViewModel, IDisposable
{
    private readonly MusicExportService _export;
    private readonly IReadOnlyList<Guid> _songs;
    private readonly string _name;
    private readonly IFilePicker _files;
    private readonly LocalizationService _localization;
    private readonly CancellationTokenSource _cancellation = new();

    /// <param name="name">Önerilen dosya adı, uzantısız.</param>
    public MusicExportViewModel(
        MusicExportService export, IReadOnlyList<Guid> songs, string name, bool hasConverter, IFilePicker files, LocalizationService localization)
        : base(localization["MusicExport_Title"])
    {
        (_export, _songs, _name, _files, _localization) = (export, songs, name, files, localization);

        // FLAC olarak saklanan şarkı kopyalandığı için dönüştürme aracı olmadan da aktarılabilir.
        Formats = [.. Enum.GetValues<MusicFormat>().Where(format => hasConverter || format == MusicFormat.Flac)
            .Select(format => new Choice<MusicFormat>(format, localization[$"MusicExport_{format}"]))];
        Format = Formats[0];
        Text = IsArchive ? localization.Format("MusicExport_Many", songs.Count) : localization.Format("MusicExport_One", name);
    }

    public string Text { get; }

    public IReadOnlyList<Choice<MusicFormat>> Formats { get; }

    [ObservableProperty]
    public partial Choice<MusicFormat>? Format { get; set; }

    public bool IsArchive => _songs.Count > 1;

    public MusicExportResult? Result { get; private set; }

    public string? Path { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsRunning { get; private set; }

    public bool IsIdle => !IsRunning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    public partial double Progress { get; private set; }

    public string ProgressText => Progress.ToString("P0", _localization.Culture);

    /// <summary>Kutu kapanırsa (ör. hesap kilitlenirse) iş de durur.</summary>
    public void Dispose() => _cancellation.Cancel();

    /// <summary>Süren işte önce dönüştürme durur ve geçici dosyalar silinir, sonra kutu kapanır.</summary>
    protected override bool ConfirmCancel()
    {
        _cancellation.Cancel();
        return IsIdle;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task StartAsync()
    {
        var format = Format!.Value;
        var extension = IsArchive ? ".zip" : MusicExportService.ExtensionOf(format);
        if (await _files.PickTargetAsync(Title, _name, extension[1..]) is not { } path)
        {
            return;
        }

        IsRunning = true;
        Path = path;
        Result = await _export.ExportAsync(
            _songs, format, path, IsArchive, _localization["Artist_Unknown"], report => MusicExportText.Describe(report, _localization),
            new Progress<double>(value => Progress = Math.Round(value, 2)), _cancellation.Token);
        IsRunning = false;
        Close(accepted: true);
    }
}
