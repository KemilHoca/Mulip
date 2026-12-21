using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace Mulip.Desktop.Views;

/// <summary>
/// Eşit boylu kartları satırlara dizer ve yalnız ekranda görünenleri oluşturur; binlerce kartta da akıcı kalır.
/// Avalonia'nın hazır sarmalı paneli bütün öğeleri birden oluşturduğu için yazıldı.
/// </summary>
public sealed class VirtualizingTilePanel : VirtualizingPanel
{
    public static readonly StyledProperty<double> TileWidthProperty =
        AvaloniaProperty.Register<VirtualizingTilePanel, double>(nameof(TileWidth), 180);

    public static readonly StyledProperty<double> TileHeightProperty =
        AvaloniaProperty.Register<VirtualizingTilePanel, double>(nameof(TileHeight), 240);

    private static readonly AttachedProperty<object?> RecycleKeyProperty =
        AvaloniaProperty.RegisterAttached<VirtualizingTilePanel, Control, object?>("RecycleKey");

    /// <summary>Tek satırda kartların altında yatay kaydırma çubuğuna ayrılan yer; çubuk kart yazısını örtmez.</summary>
    private const double ScrollBarSpace = 16;

    private readonly SortedDictionary<int, Control> _realized = [];
    private readonly Dictionary<object, Stack<Control>> _recycled = [];
    private Rect _viewport;
    private int _columns = 1;

    static VirtualizingTilePanel() => AffectsMeasure<VirtualizingTilePanel>(TileWidthProperty, TileHeightProperty);

    public VirtualizingTilePanel() => EffectiveViewportChanged += (_, e) =>
    {
        _viewport = e.EffectiveViewport;
        InvalidateMeasure();
    };

    /// <param name="heightKey">Yükseklik, yoğunluk ve yazı boyutu ayarıyla değişen tasarım değişkeninden gelir.</param>
    public static VirtualizingTilePanel Create(double width, string heightKey, bool isSingleRow = false) => new()
    {
        TileWidth = width,
        IsSingleRow = isSingleRow,
        [!TileHeightProperty] = new DynamicResourceExtension(heightKey),
    };

    /// <summary>Kartlar tek satırda, yatay kaydırmayla. Raflar kısa olduğu için hepsi birden oluşturulur.</summary>
    public bool IsSingleRow { get; init; }

    /// <summary>En küçük kart genişliği; kartlar satırı dolduracak kadar genişler.</summary>
    public double TileWidth
    {
        get => GetValue(TileWidthProperty);
        set => SetValue(TileWidthProperty, value);
    }

    public double TileHeight
    {
        get => GetValue(TileHeightProperty);
        set => SetValue(TileHeightProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (IsSingleRow)
        {
            _columns = Math.Max(1, Items.Count);
            for (var index = 0; index < Items.Count; index++)
            {
                Realize(index).Measure(new Size(TileWidth, TileHeight));
            }

            return new Size(Items.Count * TileWidth, Items.Count == 0 ? 0 : TileHeight + ScrollBarSpace);
        }

        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : Math.Max(TileWidth, _viewport.Width);
        _columns = Math.Max(1, (int)(width / TileWidth));
        var tile = new Size(width / _columns, TileHeight);
        var rows = (Items.Count + _columns - 1) / _columns;

        // Görünen alanın bir satır üstü ve altı hazır tutulur. İlk ölçümde görünen alan henüz bilinmez.
        var height = _viewport.Height > 0 ? _viewport.Height : Math.Min(double.IsFinite(availableSize.Height) ? availableSize.Height : 800, 800);
        var firstRow = Math.Clamp((int)(_viewport.Y / TileHeight) - 1, 0, Math.Max(0, rows - 1));
        var lastRow = (int)((Math.Max(0, _viewport.Y) + height) / TileHeight) + 1;
        var (first, last) = (firstRow * _columns, Math.Min(Items.Count, (lastRow + 1) * _columns) - 1);

        foreach (var index in _realized.Keys.Where(index => index < first || index > last).ToList())
        {
            // Klavye odağındaki kart kaydırılınca da yaşar; odak kaybolmaz.
            if (!_realized[index].IsKeyboardFocusWithin)
            {
                Recycle(index);
            }
        }

        for (var index = first; index <= last; index++)
        {
            Realize(index);
        }

        foreach (var container in _realized.Values)
        {
            container.Measure(tile);
        }

        return new Size(width, rows * TileHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var width = IsSingleRow ? TileWidth : finalSize.Width / _columns;
        foreach (var (index, container) in _realized)
        {
            container.Arrange(new Rect(index % _columns * width, index / _columns * TileHeight, width, TileHeight));
        }

        return finalSize;
    }

    protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs e)
    {
        // Listeler her değişiklikte yeniden kurulur; tek tek kaydırma hesabı yapılmaz.
        foreach (var index in _realized.Keys.ToList())
        {
            Recycle(index);
        }

        InvalidateMeasure();
    }

    protected override Control? ScrollIntoView(int index)
    {
        if (index < 0 || index >= Items.Count)
        {
            return null;
        }

        var container = Realize(index);
        var width = IsSingleRow ? TileWidth : Bounds.Width / _columns;
        var bounds = new Rect(index % _columns * width, index / _columns * TileHeight, width, TileHeight);
        container.Measure(bounds.Size);
        container.Arrange(bounds);
        container.BringIntoView();
        return container;
    }

    protected override Control? ContainerFromIndex(int index) => _realized.GetValueOrDefault(index);

    protected override int IndexFromContainer(Control container) =>
        _realized.Where(pair => pair.Value == container).Select(pair => pair.Key).DefaultIfEmpty(-1).First();

    protected override IEnumerable<Control> GetRealizedContainers() => _realized.Values;

    protected override IInputElement? GetControl(NavigationDirection direction, IInputElement? from, bool wrap)
    {
        var index = from is Control control ? IndexFromContainer(control) : -1;
        var target = direction switch
        {
            NavigationDirection.First => 0,
            NavigationDirection.Last => Items.Count - 1,
            NavigationDirection.Left or NavigationDirection.Previous => index - 1,
            NavigationDirection.Right or NavigationDirection.Next => index + 1,
            NavigationDirection.Up => index - _columns,
            NavigationDirection.Down => index + _columns,
            NavigationDirection.PageUp => Math.Max(0, index - PageSize()),
            NavigationDirection.PageDown => Math.Min(Items.Count - 1, index + PageSize()),
            _ => -1,
        };
        return target == index ? from : ScrollIntoView(target);
    }

    private int PageSize() => Math.Max(1, (int)(_viewport.Height / TileHeight)) * _columns;

    private Control Realize(int index)
    {
        if (_realized.TryGetValue(index, out var existing))
        {
            return existing;
        }

        var generator = ItemContainerGenerator!;
        var item = Items[index];
        Control container;
        if (!generator.NeedsContainer(item, index, out var recycleKey))
        {
            container = (Control)item!;
            AddInternalChild(container);
        }
        else if (recycleKey is not null && _recycled.TryGetValue(recycleKey, out var pool) && pool.TryPop(out var recycled))
        {
            container = recycled;
            container.SetCurrentValue(IsVisibleProperty, true);
        }
        else
        {
            container = generator.CreateContainer(item, index, recycleKey);
            container.SetValue(RecycleKeyProperty, recycleKey);
            AddInternalChild(container);
        }

        generator.PrepareItemContainer(container, item, index);
        _realized[index] = container;
        generator.ItemContainerPrepared(container, item, index);
        return container;
    }

    private void Recycle(int index)
    {
        var container = _realized[index];
        _realized.Remove(index);
        ItemContainerGenerator!.ClearItemContainer(container);
        if (container.GetValue(RecycleKeyProperty) is { } key)
        {
            container.SetCurrentValue(IsVisibleProperty, false);
            if (!_recycled.TryGetValue(key, out var pool))
            {
                _recycled[key] = pool = new();
            }

            pool.Push(container);
        }
        else
        {
            RemoveInternalChild(container);
        }
    }
}
