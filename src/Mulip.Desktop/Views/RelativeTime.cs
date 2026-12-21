using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Mulip.Desktop.Views;

/// <summary>
/// "10 saniye önce" gibi geçen süreyi yazar ve ekrandayken her saniye yeniler. Bir haftadan eskiyse tarihi yazar. Bütün örnekler tek zamanlayıcıyı paylaşır;
/// ekranda hiçbiri yoksa zamanlayıcı durur.
/// </summary>
public sealed class RelativeTime : TextBlock
{
    public static readonly StyledProperty<DateTimeOffset?> TimeProperty = AvaloniaProperty.Register<RelativeTime, DateTimeOffset?>(nameof(Time));

    private static readonly List<RelativeTime> Shown = [];
    private static DispatcherTimer? _timer;

    /// <summary>Testler saati ileri alabilsin diye.</summary>
    public static TimeProvider Clock { get; set; } = TimeProvider.System;

    public DateTimeOffset? Time
    {
        get => GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    /// <summary>
    /// Geçen süreyi okunur yazıya çevirir; <paramref name="text"/> dildeki kalıbı verir. Bir dakikaya kadar saniye, bir saate
    /// kadar dakika, bir güne kadar saat, bir haftaya kadar gün yazar; daha eskiyse <c>null</c> döner ve tarih yazılır.
    /// </summary>
    public static string? Describe(TimeSpan age, Func<string, string?> text)
    {
        if (age < TimeSpan.FromSeconds(1))
        {
            return text("Time_AgoNow");
        }

        if (age.TotalDays >= 7)
        {
            return null;
        }

        var (unit, count) = age.TotalMinutes < 1 ? ("Second", (int)age.TotalSeconds)
            : age.TotalHours < 1 ? ("Minute", (int)age.TotalMinutes)
            : age.TotalDays < 1 ? ("Hour", (int)age.TotalHours)
            : ("Day", (int)age.TotalDays);
        return text($"Time_Ago{unit}{(count == 1 ? "" : "s")}") is { } format ? string.Format(CultureInfo.CurrentCulture, format, count) : null;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TimeProperty)
        {
            Refresh();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Shown.Add(this);
        if (_timer is null)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (_, _) => Shown.ToList().ForEach(item => item.Refresh());
            _timer.Start();
        }

        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Shown.Remove(this);
        if (Shown.Count == 0)
        {
            _timer?.Stop();
            _timer = null;
        }
    }

    private void Refresh() =>
        Text = Time is not { } time ? null
            : Describe(Clock.GetUtcNow() - time, key => this.TryFindResource($"Str.{key}", out var value) ? value as string : null)
                ?? time.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);
}
