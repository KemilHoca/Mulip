using CommunityToolkit.Mvvm.ComponentModel;
using Mulip.Application.Diagnostics;
using Mulip.Application.Workspaces;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <param name="Ratio">Toplamın ne kadarı olduğu, 0–1.</param>
public sealed record StorageRow(string Name, string Size, double Ratio);

/// <summary>Ayarlar'daki "Kapladığı alan" bölümü. Ölçüm, sayfa her açıldığında arka planda yapılır.</summary>
public sealed partial class StorageUsageViewModel : ObservableObject, IDisposable
{
    private readonly IWorkspace _workspace;
    private readonly LocalizationService _localization;
    private readonly CancellationTokenSource _closing = new();
    private StorageUsage? _usage;
    private bool _isMeasuring;
    private bool _hasFailed;

    public StorageUsageViewModel(IWorkspace workspace, LocalizationService localization)
    {
        (_workspace, _localization) = (workspace, localization);
        _localization.LanguageChanged += OnLanguageChanged;
    }

    public string TotalText => _usage is { } usage ? AudioText.Size(usage.Total)
        : _localization[_hasFailed ? "Storage_Failed" : "Storage_Measuring"];

    public IReadOnlyList<StorageRow> Rows => _usage is not { } usage ? [] :
    [
        Row("Storage_Songs", usage.Songs, usage.Total),
        Row("Storage_Videos", usage.Videos, usage.Total),
        Row("Storage_Images", usage.Images, usage.Total),
        Row("Storage_Other", usage.Other, usage.Total),
    ];

    public async Task RefreshAsync()
    {
        if (_isMeasuring || _closing.IsCancellationRequested)
        {
            return;
        }

        _isMeasuring = true;
        try
        {
            (_usage, _hasFailed) = (await _workspace.Inspector.MeasureAsync(_closing.Token), false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("storage-usage", exception);
            (_usage, _hasFailed) = (null, true);
        }
        finally
        {
            _isMeasuring = false;
        }

        OnPropertyChanged(string.Empty);
    }

    public void Dispose()
    {
        _localization.LanguageChanged -= OnLanguageChanged;
        _closing.Cancel();
        _closing.Dispose();
    }

    private StorageRow Row(string name, long size, long total) =>
        new(_localization[name], AudioText.Size(size), total == 0 ? 0 : (double)size / total);

    private void OnLanguageChanged(object? sender, EventArgs e) => OnPropertyChanged(string.Empty);
}
