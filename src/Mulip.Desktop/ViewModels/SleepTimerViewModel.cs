using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Özel uyku zamanı: dakika ("90") veya saat ("23:30") yazılır.</summary>
public sealed partial class SleepTimerViewModel(LocalizationService localization, TimeProvider clock)
    : DialogViewModel(localization["Sleep_Title"])
{
    private const int MaxMinutes = 24 * 60;

    public DateTimeOffset EndsAt { get; private set; }

    [ObservableProperty]
    public partial string? Time { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private void Start()
    {
        if (Parse(Time, clock.GetLocalNow()) is not { } endsAt)
        {
            Error = localization["Sleep_Invalid"];
            return;
        }

        EndsAt = endsAt;
        Close(accepted: true);
    }

    /// <summary>Bugün geçmiş bir saat, yarının saati sayılır.</summary>
    public static DateTimeOffset? Parse(string? text, DateTimeOffset now)
    {
        text = text?.Trim();
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes))
        {
            return minutes is > 0 and <= MaxMinutes ? now.AddMinutes(minutes) : null;
        }

        if (!TimeOnly.TryParseExact(text, ["H:mm", "H.mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return null;
        }

        var today = DateOnly.FromDateTime(now.DateTime).ToDateTime(time);
        return new DateTimeOffset(today <= now.DateTime ? today.AddDays(1) : today, now.Offset);
    }
}
