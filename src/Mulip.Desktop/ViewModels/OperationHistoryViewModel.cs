using CommunityToolkit.Mvvm.ComponentModel;
using Mulip.Application.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed record OperationRow(string Title, string Details);

/// <summary>Ayarlar'daki işlem geçmişi.</summary>
public sealed class OperationHistoryViewModel : ObservableObject, IDisposable
{
    private readonly OperationLog _log;
    private readonly LocalizationService _localization;

    public OperationHistoryViewModel(OperationLog log, LocalizationService localization)
    {
        (_log, _localization) = (log, localization);
        _log.Changed += OnChanged;
        _localization.LanguageChanged += OnChanged;
    }

    public IReadOnlyList<OperationRow> Rows =>
        [.. _log.Items.Where(item => OperationKinds.All.Contains(item.Kind)).Select(item => new OperationRow(TitleOf(item), DetailsOf(item)))];

    public bool IsEmpty => _log.Items.Count == 0;

    public void Dispose()
    {
        _log.Changed -= OnChanged;
        _localization.LanguageChanged -= OnChanged;
    }

    private string TitleOf(OperationRecord item)
    {
        var kind = _localization[$"Operation_{item.Kind}"];
        var title = char.ToUpper(kind[0], _localization.Culture) + kind[1..];
        var subject = item.Name ?? (item.Step is { } step && OperationKinds.All.Contains(step) ? _localization[$"Operation_{step}"] : null);
        return subject is null ? title : $"{title}: {subject}";
    }

    private string DetailsOf(OperationRecord item)
    {
        var time = item.At.ToLocalTime().ToString("g", _localization.Culture);
        var result = !item.Succeeded ? _localization["Operation_Failed"]
            : item.Count > 1 ? _localization.Format("Operation_Count", item.Count)
            : _localization["Operation_Succeeded"];
        return $"{time} · {result}";
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
