using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>
/// Kuyruk listesinin satırları (özellik turu 2, 7. madde). Çalınıp geçilen şarkı sola kayarak kaybolur, geri gelince veya
/// kuyruğa eklenince sağa kayarak belirir; öteki satırlar boşluğu kaydırarak kapatır veya açar. ViewModel'in listesi hemen
/// değişir; burada giden satır, hareketi bitene dek ekranda tutulur. Hareket azaltma açıksa liste doğrudan yenilenir.
/// </summary>
public sealed class QueueRows
{
    public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(200);

    /// <summary>Satırın yana kayma payı.</summary>
    private const double Slide = 36;

    private readonly ListBox _list;
    private readonly ObservableCollection<QueueRow> _rows = [];
    private IReadOnlyList<QueueRow> _target = [];
    private IDisposable? _leaving;

    public QueueRows(ListBox list)
    {
        _list = list;
        list.ItemsSource = _rows;
    }

    /// <summary>Ekrandaki satırlar; giden satır hareketi bitene dek buradadır.</summary>
    public IReadOnlyList<QueueRow> Shown => _rows;

    /// <summary>Listeyi verilen satırlara getirir.</summary>
    public void Show(IReadOnlyList<QueueRow> rows, bool animates)
    {
        if (_leaving is not null)
        {
            if (rows.SequenceEqual(_target))
            {
                return;
            }

            Finish();
        }

        _target = rows;
        if (_rows.SequenceEqual(rows))
        {
            return;
        }

        // Ortak satır yoksa bu yeni bir kuyruktur; satır satır hareket anlamsız olur.
        animates = animates && !RowShift.IsMotionReduced(_list) && _rows.Any(rows.Contains);
        var gone = _rows.Except(rows).ToHashSet();
        if (!animates || !_list.GetRealizedContainers().Any(container => IsIn(gone, container)))
        {
            Arrange(animates);
            return;
        }

        var closed = 0.0;
        foreach (var container in _list.GetRealizedContainers().OrderBy(_list.IndexFromContainer))
        {
            var isGone = IsIn(gone, container);
            Animate(container);
            container.RenderTransform = Translate(isGone ? -Slide : 0, -closed);
            if (isGone)
            {
                container.Opacity = 0;
                closed += container.Bounds.Height;
            }
        }

        _leaving = DispatcherTimer.RunOnce(Finish, Duration);
    }

    /// <summary>Süren hareketi bekletmeden bitirir.</summary>
    public void Finish()
    {
        if (_leaving is { } leaving)
        {
            leaving.Dispose();
            _leaving = null;
            foreach (var container in _list.GetRealizedContainers())
            {
                Reset(container);
            }

            Arrange(animates: true);
        }
    }

    /// <summary>Satırları en az değişiklikle hedef sıraya koyar; seçim ve kaydırma yerinde kalır.</summary>
    private void Arrange(bool animates)
    {
        var arrived = _target.Except(_rows).ToHashSet();
        var kept = _target.ToHashSet();
        for (var index = _rows.Count - 1; index >= 0; index--)
        {
            if (!kept.Contains(_rows[index]))
            {
                _rows.RemoveAt(index);
            }
        }

        for (var index = 0; index < _target.Count; index++)
        {
            if (index < _rows.Count && ReferenceEquals(_rows[index], _target[index]))
            {
                continue;
            }

            var from = _rows.IndexOf(_target[index]);
            if (from >= 0)
            {
                _rows.Move(from, index);
            }
            else
            {
                _rows.Insert(index, _target[index]);
            }
        }

        if (animates && arrived.Count > 0)
        {
            Enter(arrived);
        }
    }

    private void Enter(HashSet<QueueRow> arrived)
    {
        _list.UpdateLayout();
        var containers = _list.GetRealizedContainers().OrderBy(_list.IndexFromContainer).ToList();
        var opened = 0.0;
        foreach (var container in containers)
        {
            var isNew = IsIn(arrived, container);
            opened += isNew ? container.Bounds.Height : 0;
            container.Transitions = null;
            container.RenderTransform = Translate(isNew ? -Slide : 0, isNew ? 0 : -opened);
            container.Opacity = isNew ? 0 : 1;
        }

        foreach (var container in containers)
        {
            Animate(container);
            container.RenderTransform = Translate(0, 0);
            container.Opacity = 1;
        }
    }

    private static bool IsIn(HashSet<QueueRow> rows, Control container) => container.DataContext is QueueRow row && rows.Contains(row);

    private static void Reset(Control container)
    {
        container.Transitions = null;
        container.RenderTransform = null;
        container.Opacity = 1;
    }

    private static void Animate(Control container)
    {
        var easing = new CubicEaseOut();
        container.Transitions =
        [
            new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = Duration, Easing = easing },
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = Duration, Easing = easing },
        ];
    }

    private static TransformOperations Translate(double x, double y)
    {
        var builder = TransformOperations.CreateBuilder(1);
        builder.AppendTranslate(x, y);
        return builder.Build();
    }
}
