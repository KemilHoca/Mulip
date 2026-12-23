using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>
/// Ayarlar sayfası. Sağdaki bölüm adları kartların başlıklarından kurulur; yeni bir kart eklenince ayrıca yazılmaz
/// (23.12.2026, 1. madde).
/// </summary>
public sealed partial class SettingsView : UserControl
{
    /// <summary>Kartlar bundan dar kalacaksa bölüm adları gizlenir.</summary>
    private const double MinWidthWithIndex = 640;

    /// <summary>Bölüm adlarının kartlardan aldığı genişlik.</summary>
    private const double IndexSpace = 176;

    /// <summary>Gidilen kartın üst kenardan uzaklığı; sol üstteki sayfa düğmelerinin altında kalmaz.</summary>
    private const double TopGap = 56;

    private readonly List<(Border Card, Button Item)> _sections = [];

    /// <summary>Tıklanan bölüm ve oraya gidince oluşan kaydırma yeri; sayfanın sonundaki kısa bölümler tepeye çıkamaz.</summary>
    private (Border Card, double Offset)? _chosen;

    public SettingsView()
    {
        InitializeComponent();
        foreach (var card in Cards.Children.OfType<Border>())
        {
            var title = card.GetLogicalDescendants().OfType<TextBlock>().First(text => text.Classes.Contains("h3"));
            var item = new Button { Classes = { "index" } };
            item[!ContentControl.ContentProperty] = title[!TextBlock.TextProperty];
            item[!IsVisibleProperty] = card[!IsVisibleProperty];
            item.Click += (_, _) => GoTo(card);
            _sections.Add((card, item));
            IndexItems.Children.Add(item);
        }

        Scroller.ScrollChanged += (_, _) => ShowCurrent();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        var hasRoom = e.NewSize.Width >= MinWidthWithIndex;
        Index.IsVisible = hasRoom;
        Body.Margin = new Thickness(0, 0, hasRoom ? IndexSpace : 0, 0);
    }

    private void GoTo(Border card)
    {
        Scroller.Offset = new Vector(0, Math.Clamp(TopOf(card) - TopGap, 0, Math.Max(0, Scroller.Extent.Height - Scroller.Viewport.Height)));
        _chosen = (card, Scroller.Offset.Y);
        ShowCurrent();
    }

    private double TopOf(Border card) => card.TranslatePoint(default, Body)?.Y ?? 0;

    /// <summary>Ekranın üst bölümündeki kartın adı vurgulanır.</summary>
    private void ShowCurrent()
    {
        if (_chosen is { } chosen && Math.Abs(chosen.Offset - Scroller.Offset.Y) > 1)
        {
            _chosen = null;
        }

        var shown = _sections.Where(section => section.Card.IsVisible).ToList();
        var line = Scroller.Offset.Y + TopGap + 40;
        var isAtEnd = Scroller.Offset.Y > 0 && Scroller.Offset.Y >= Scroller.Extent.Height - Scroller.Viewport.Height - 1;
        var current = _chosen?.Card ?? (isAtEnd ? shown[^1] : shown.LastOrDefault(section => TopOf(section.Card) <= line, shown[0])).Card;
        foreach (var (card, item) in _sections)
        {
            var isCurrent = card == current;
            if (isCurrent && !item.Classes.Contains("current"))
            {
                item.BringIntoView();
            }

            item.Classes.Set("current", isCurrent);
        }
    }
}
