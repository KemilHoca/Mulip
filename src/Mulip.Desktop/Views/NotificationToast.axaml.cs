using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.Views;

/// <summary>
/// İşlem sonucu mesajı. <see cref="Floats"/> açıkken içeriğin önünde yarı saydam durur; yer kaplamaz, kayarak gelir ve
/// kayarak gider.
/// </summary>
public sealed partial class NotificationToast : UserControl
{
    public static readonly StyledProperty<bool> FloatsProperty = AvaloniaProperty.Register<NotificationToast, bool>(nameof(Floats));

    public static readonly StyledProperty<Notification?> ShownProperty = AvaloniaProperty.Register<NotificationToast, Notification?>(nameof(Shown));

    /// <summary>Yüzen mesajın zemininin görünürlüğü; arkasındaki kapak hafifçe seçilir.</summary>
    private const double FloatingFill = 0.85;

    private NotificationService? _service;

    public NotificationToast() => InitializeComponent();

    public bool Floats
    {
        get => GetValue(FloatsProperty);
        set => SetValue(FloatsProperty, value);
    }

    /// <summary>Çizilen mesaj. Mesaj kapanınca da kalır ki kayarak giderken yazısı kaybolmasın.</summary>
    public Notification? Shown
    {
        get => GetValue(ShownProperty);
        private set => SetValue(ShownProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(DataContext as NotificationService);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch(null);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (TopLevel.GetTopLevel(this) is not null)
        {
            Watch(DataContext as NotificationService);
        }
    }

    private void Watch(NotificationService? service)
    {
        _service?.PropertyChanged -= OnServiceChanged;
        _service = service;
        _service?.PropertyChanged += OnServiceChanged;
        Refresh();
    }

    private void OnServiceChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var current = _service?.Current;
        Shown = current ?? Shown;
        ToastFill.Opacity = Floats ? FloatingFill : 1;
        if (Floats)
        {
            Presence.SetIsOpen(this, current is not null);
        }
        else
        {
            IsVisible = current is not null;
        }
    }
}
