using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

public sealed class LinkOpenedEventArgs(RoutedEvent routedEvent, TextLink link) : RoutedEventArgs(routedEvent)
{
    public TextLink Link { get; } = link;
}

/// <summary>
/// İçindeki sanatçı ve albüm adlarına tıklanabilen yazı. İmleç adın üstündeyken adın altı çizilir; tıklanınca
/// <see cref="OpenedEvent"/> yükselir ve sayfayı <see cref="ShellView"/> açar. Listede yazının boş kısmı satırın kendisi gibi davranır.
/// </summary>
public sealed class LinkedTextBlock : TextBlock
{
    public static readonly StyledProperty<LinkedText?> LinksProperty = AvaloniaProperty.Register<LinkedTextBlock, LinkedText?>(nameof(Links));

    public static readonly RoutedEvent<LinkOpenedEventArgs> OpenedEvent =
        RoutedEvent.Register<LinkedTextBlock, LinkOpenedEventArgs>("Opened", RoutingStrategies.Bubble);

    private static readonly Cursor Hand = new(StandardCursorType.Hand);

    private TextLinkRange? _hovered;

    /// <summary>Basılan ad; bırakınca aynı addaysa açılır.</summary>
    private TextLinkRange? _pressed;

    /// <summary>Yazının denetim içinde çizildiği yer.</summary>
    private Point _origin;

    public LinkedTextBlock()
    {
        // Zemini olmayan yazının harf araları fareyi görmez.
        Background = Brushes.Transparent;
        Tapped += OnTapped;
    }

    public LinkedText? Links
    {
        get => GetValue(LinksProperty);
        set => SetValue(LinksProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    public override string ToString() => Links?.Text ?? "";

    /// <summary>Bağlantının denetim içindeki yeri; satıra bölünen ad birden çok dikdörtgendir.</summary>
    public IReadOnlyList<Rect> BoundsOf(TextLinkRange link) =>
        [.. TextLayout.HitTestTextRange(link.Start, link.Length).Select(area => area.Translate(_origin))];

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LinksProperty)
        {
            SetHovered(null);
            Text = Links?.Text;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        SetHovered(LinkAt(e.GetPosition(this)));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHovered(null);
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        base.RenderTextLayout(context, origin);
        _origin = origin;
        if (_hovered is not { } link || TextLayout.TextLines is not [var line, ..])
        {
            return;
        }

        var pen = new Pen(Foreground);
        foreach (var area in BoundsOf(link))
        {
            var y = Math.Round(area.Top + line.Baseline) + 2.5;
            context.DrawLine(pen, new(area.Left, y), new(area.Right, y));
        }
    }

    /// <summary>
    /// Basış başka işe yaradıysa (ör. orta tuşla kaydırmayı durduran tıklama) bu denetime gelmez; o zaman ad da açılmaz.
    /// </summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _pressed = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ? LinkAt(e.GetPosition(this)) : null;
    }

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        // Ctrl ve Shift ile satır seçilir.
        var pressed = _pressed;
        _pressed = null;
        if (e.KeyModifiers == KeyModifiers.None && LinkAt(e.GetPosition(this)) is { } range && range == pressed)
        {
            e.Handled = true;
            RaiseEvent(new LinkOpenedEventArgs(OpenedEvent, range.Link));
        }
    }

    private TextLinkRange? LinkAt(Point point)
    {
        foreach (var link in Links?.Links ?? [])
        {
            if (BoundsOf(link).Any(area => area.Contains(point)))
            {
                return link;
            }
        }

        return null;
    }

    private void SetHovered(TextLinkRange? link)
    {
        if (link == _hovered)
        {
            return;
        }

        _hovered = link;
        Cursor = link is null ? null : Hand;
        InvalidateVisual();
    }
}
