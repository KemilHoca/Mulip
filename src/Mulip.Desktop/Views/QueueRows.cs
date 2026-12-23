using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>
/// Kuyruk listesinin satırları (özellik turu 2, 7. madde). Çalınıp geçilen şarkı sola kayarak kaybolur, geri gelince veya
/// kuyruğa eklenince sağa kayarak belirir; öteki satırlar boşluğu kaydırarak kapatır veya açar. Hareket azaltma açıksa liste
/// doğrudan yenilenir.
/// <para>
/// Liste hareket başlamadan yeni hâlini alır: giden satırların yalnız görüntüsü önde kayar, kalanlar eski yerlerinden yeni
/// yerlerine gelir. Hareket bitince değişen bir şey kalmadığı için satırlar titremez (hata: 22.12.2026, 10. madde).
/// </para>
/// </summary>
public sealed class QueueRows
{
    private static readonly TimeSpan LeaveTime = TimeSpan.FromMilliseconds(260);
    private static readonly TimeSpan MoveTime = TimeSpan.FromMilliseconds(260);

    /// <summary>Giden satır yolu açtıktan sonra kalanlar yukarı kayar.</summary>
    private static readonly TimeSpan MoveDelay = TimeSpan.FromMilliseconds(130);

    /// <summary>Gelen satırın yana kayma payı.</summary>
    private const double Slide = 36;

    private readonly ListBox _list;
    private readonly Canvas _leaving;
    private readonly ObservableCollection<QueueRow> _rows = [];

    /// <param name="leaving">Listenin tam önünde duran, giden satırların görüntüsünü taşıyan alan.</param>
    public QueueRows(ListBox list, Canvas leaving)
    {
        (_list, _leaving) = (list, leaving);
        list.ItemsSource = _rows;
    }

    public IReadOnlyList<QueueRow> Shown => _rows;

    /// <summary>Listeyi verilen satırlara getirir.</summary>
    public void Show(IReadOnlyList<QueueRow> rows, bool animates)
    {
        if (_rows.SequenceEqual(rows))
        {
            return;
        }

        // Ortak satır yoksa bu yeni bir kuyruktur; satır satır hareket anlamsız olur. Yalnız sıra değiştiyse satırlar zaten yerindedir.
        var gone = _rows.Except(rows).ToHashSet();
        var arrived = rows.Except(_rows).ToHashSet();
        if (!animates || RowShift.IsMotionReduced(_list) || gone.Count == _rows.Count || (gone.Count == 0 && arrived.Count == 0))
        {
            Finish();
            Arrange(rows);
            return;
        }

        // Yeni satır başa gelince liste kendiliğinden aşağı kayabilir; başta olup olmadığına bu yüzden önceden bakılır.
        var isAtTop = _list.Scroll is null || _list.Scroll.Offset.Y < 1;
        var before = VisibleRows();
        ShowLeaving([.. before.Where(place => gone.Contains(place.Row))]);
        Arrange(rows);
        _list.UpdateLayout();
        KeepPlace(before, isAtTop);
        Move(before.ToDictionary(place => place.Row, place => place.Top), arrived);
    }

    /// <summary>Süren hareketi bekletmeden bitirir.</summary>
    public void Finish()
    {
        _leaving.Children.Clear();
        foreach (var container in _list.GetRealizedContainers())
        {
            container.Transitions = null;
            container.RenderTransform = null;
            container.Opacity = 1;
        }
    }

    private sealed record Place(QueueRow Row, double Top, double Height);

    /// <summary>Görünen satırlar ve listenin üst kenarına uzaklıkları; süren hareket de sayılır.</summary>
    private List<Place> VisibleRows() =>
    [
        .. from container in _list.GetRealizedContainers()
           where container.DataContext is QueueRow
           let top = container.TranslatePoint(default, _list)?.Y
           where top is not null && top < _list.Bounds.Height && top + container.Bounds.Height > 0
           orderby top
           select new Place((QueueRow)container.DataContext!, top.Value, container.Bounds.Height),
    ];

    /// <summary>Giden satırların görüntüsü alınır; görüntü tam genişlikte sola kayarken solar.</summary>
    private void ShowLeaving(List<Place> gone)
    {
        var scale = TopLevel.GetTopLevel(_list)?.RenderScaling ?? 1;
        var size = PixelSize.FromSize(_list.Bounds.Size, scale);
        if (gone.Count == 0 || size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        var picture = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
        picture.Render(_list);
        foreach (var place in gone)
        {
            var top = Math.Max(0, (int)Math.Round(place.Top * scale));
            var bottom = Math.Min(size.Height, (int)Math.Round((place.Top + place.Height) * scale));
            if (bottom <= top)
            {
                continue;
            }

            var row = new Image
            {
                Source = Cut(picture, new PixelRect(0, top, size.Width, bottom - top)),
                Stretch = Stretch.Fill,
                Width = size.Width / scale,
                Height = (bottom - top) / scale,
                RenderTransform = Translate(0, 0),
            };
            Canvas.SetTop(row, top / scale);
            _leaving.Children.Add(row);
            Animate(row, LeaveTime, TimeSpan.Zero, new QuadraticEaseOut(), new CubicEaseIn());
            row.RenderTransform = Translate(-row.Width, 0);
            row.Opacity = 0;

            // Süreyle değil, hareketin sonuyla kaldırılır; bilgisayar o an yavaşlasa da kayma yarıda kesilmez.
            row.PropertyChanged += (_, e) =>
            {
                if (e.Property == Visual.OpacityProperty && row.Opacity <= 0)
                {
                    Dispatcher.UIThread.Post(() => _leaving.Children.Remove(row));
                }
            };
        }
    }

    /// <summary>
    /// Görüntünün bir satırını ayrı resim yapar. <see cref="CroppedBitmap"/> kullanılmaz: ekran ölçeği %100 değilken satırı
    /// büyütülmüş çizer.
    /// </summary>
    private static WriteableBitmap Cut(RenderTargetBitmap picture, PixelRect area)
    {
        var row = new WriteableBitmap(area.Size, new Vector(96, 96), picture.Format, picture.AlphaFormat);
        using var pixels = row.Lock();
        picture.CopyPixels(area, pixels.Address, pixels.RowBytes * area.Height, pixels.RowBytes);
        return row;
    }

    /// <summary>
    /// Liste baştaysa veya yeni ilk satır zaten görünüyorsa liste başta durur; önceki şarkıya dönünce o şarkı da görünür
    /// (23.12.2026). Kullanıcı aşağı kaydırdıysa baktığı satırlar yerinden oynamaz.
    /// </summary>
    private void KeepPlace(List<Place> before, bool isAtTop)
    {
        if (_list.Scroll is not ScrollViewer scroller || _rows.Count == 0 || before.Count == 0)
        {
            return;
        }

        var kept = before.Where(place => _rows.Contains(place.Row)).ToList();
        if (isAtTop || kept.Count == 0 || kept.Any(place => place.Row == _rows[0]))
        {
            scroller.Offset = default;
            _list.UpdateLayout();
            return;
        }

        var anchor = kept[0];
        var index = _rows.IndexOf(anchor.Row);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            // Satır daha kurulmadıysa yeri satır boyundan tahmin edilir, kurulunca düzeltilir.
            var top = _list.ContainerFromIndex(index) is { } container ? container.Bounds.Top : index * anchor.Height;
            scroller.Offset = new Vector(0, Math.Max(0, top - anchor.Top));
            _list.UpdateLayout();
        }
    }

    /// <summary>Kalan satırlar eski yerlerinden, gelenler soldan yerlerine kayar.</summary>
    private void Move(Dictionary<QueueRow, double> before, HashSet<QueueRow> arrived)
    {
        var containers = _list.GetRealizedContainers().Where(container => container.DataContext is QueueRow)
            .OrderBy(_list.IndexFromContainer).ToList();
        var starts = new List<(Control Container, Vector From)>();
        var last = 0.0;
        foreach (var container in containers)
        {
            container.Transitions = null;
            container.RenderTransform = null;
        }

        foreach (var container in containers)
        {
            var row = (QueueRow)container.DataContext!;
            var top = container.TranslatePoint(default, _list)?.Y ?? 0;
            if (before.TryGetValue(row, out var old))
            {
                last = old - top;
            }

            // Ekranın dışından gelen satır, önündeki satırla aynı yolu alır.
            starts.Add((container, arrived.Contains(row) ? new Vector(-Slide, 0) : new Vector(0, last)));
        }

        foreach (var (container, from) in starts)
        {
            var isNew = from.X != 0;
            container.Opacity = isNew ? 0 : 1;
            if (from == default)
            {
                continue;
            }

            container.RenderTransform = Translate(from.X, from.Y);
            Animate(container, MoveTime, _leaving.Children.Count > 0 ? MoveDelay : TimeSpan.Zero, new CubicEaseOut());
            container.RenderTransform = Translate(0, 0);
            container.Opacity = 1;
        }
    }

    /// <summary>Satırları en az değişiklikle hedef sıraya koyar; seçim yerinde kalır.</summary>
    private void Arrange(IReadOnlyList<QueueRow> target)
    {
        var kept = target.ToHashSet();
        for (var index = _rows.Count - 1; index >= 0; index--)
        {
            if (!kept.Contains(_rows[index]))
            {
                _rows.RemoveAt(index);
            }
        }

        for (var index = 0; index < target.Count; index++)
        {
            if (index < _rows.Count && ReferenceEquals(_rows[index], target[index]))
            {
                continue;
            }

            var from = _rows.IndexOf(target[index]);
            if (from >= 0)
            {
                _rows.Move(from, index);
            }
            else
            {
                _rows.Insert(index, target[index]);
            }
        }
    }

    private static void Animate(Control control, TimeSpan duration, TimeSpan delay, Easing easing, Easing? fading = null) => control.Transitions =
    [
        new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = duration, Delay = delay, Easing = easing },
        new DoubleTransition { Property = Visual.OpacityProperty, Duration = duration, Delay = delay, Easing = fading ?? easing },
    ];

    private static TransformOperations Translate(double x, double y)
    {
        var builder = TransformOperations.CreateBuilder(1);
        builder.AppendTranslate(x, y);
        return builder.Build();
    }
}
