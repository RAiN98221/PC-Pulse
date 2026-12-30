using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using VirtualKey = Windows.System.VirtualKey;

namespace PCPulse.Dashboard;

/// <summary>An item of a list whose order is changed by dragging.</summary>
internal interface IReorderItem
{
    /// <summary>Gets the part that follows the pointer; the rest of the item waits where it will land.</summary>
    FrameworkElement Lifted { get; }

    /// <summary>Shows the item as picked up, or as put down again.</summary>
    void ShowLifted(bool on);
}

/// <summary>
/// Dragging the items of a row or a column into another order. The dragged item follows the
/// pointer, the others step aside, a dashed frame marks where it lands, and the new order is
/// reported when it is let go. Nothing is moved in the list itself: that is for whoever keeps
/// the order.
/// </summary>
internal sealed class ReorderDrag
{
    // A press becomes a drag once the pointer has moved this far; less is a press.
    private const double StartDistance = 8;

    // How far past the ends of the list the dragged item can be pulled.
    private const double Overhang = 8;

    // The others reach their new place in about this long.
    private const double SettleMilliseconds = 70;

    private readonly Panel _list;
    private readonly FrameworkElement _slot;
    private readonly bool _horizontal;
    private readonly double _spacing;
    private readonly Thickness _slotReach;
    private readonly double _acrossLimit;
    private readonly Stopwatch _frameClock = new();

    private int _pressed = -1;
    private Point _pressedAt;
    private bool _dragging;
    private int _target;
    private int _press;
    private double[] _lengths = [];
    private double[] _starts = [];
    private double[] _shown = [];
    private double[] _wanted = [];
    private FrameworkElement[] _items = [];
    private DispatcherQueueTimer? _rehearsal;

    /// <param name="list">The row or column; its children are the items.</param>
    /// <param name="slot">The dashed frame, in a canvas that lies under the list and starts where it does.</param>
    /// <param name="spacing">The room the list leaves between two items.</param>
    /// <param name="slotReach">How far the frame reaches past an item on each side; negative for inside it.</param>
    /// <param name="acrossLimit">How far the dragged item follows the pointer away from the list's line.</param>
    public ReorderDrag(Panel list, FrameworkElement slot, bool horizontal, double spacing, Thickness slotReach, double acrossLimit)
    {
        _list = list;
        _slot = slot;
        _horizontal = horizontal;
        _spacing = spacing;
        _slotReach = slotReach;
        _acrossLimit = acrossLimit;
        _list.Unloaded += (_, _) => Cancel();
    }

    /// <summary>Raised when an item was let go in another place: the place it had and the one it takes.</summary>
    public event Action<int, int>? Moved;

    /// <summary>Raised when an item was pressed and let go without being dragged.</summary>
    public event Action? Pressed;

    /// <summary>Gets whether an item is held: pressed, or being dragged.</summary>
    public bool IsActive => _pressed >= 0;

    /// <summary>Gets whether an item is being dragged.</summary>
    public bool IsDragging => _dragging;

    /// <summary>
    /// Lets <paramref name="item"/> be dragged by <paramref name="grip"/>, which is the item itself or a
    /// handle on it. A grip that is a button has taken the press already, so those are listened to as well.
    /// </summary>
    public void Attach(UIElement grip, FrameworkElement item)
    {
        grip.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, e) =>
        {
            var point = e.GetCurrentPoint(_list);
            if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse && !point.Properties.IsLeftButtonPressed)
            {
                return;
            }

            if (Press(_list.Children.IndexOf(item), point.Position))
            {
                grip.CapturePointer(e.Pointer);
                e.Handled = true;
            }
        }), handledEventsToo: true);
        grip.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler((_, e) =>
        {
            if (IsActive)
            {
                Move(e.GetCurrentPoint(_list).Position);
                e.Handled = true;
            }
        }), handledEventsToo: true);
        grip.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, e) =>
        {
            if (IsActive)
            {
                Release();
                grip.ReleasePointerCapture(e.Pointer);
                e.Handled = true;
            }
        }), handledEventsToo: true);

        // Letting go ends the capture too, and which of the two is told first isn't promised.
        // So a lost capture gives the drag up a moment later, if it is still the same one by then.
        void GiveUpSoon()
        {
            var press = _press;
            if (IsActive)
            {
                _list.DispatcherQueue.Post(() =>
                {
                    if (press == _press)
                    {
                        Cancel();
                    }
                });
            }
        }

        grip.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) => GiveUpSoon()), handledEventsToo: true);
        grip.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler((_, _) => GiveUpSoon()), handledEventsToo: true);
        grip.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (e.Key == VirtualKey.Escape && IsActive)
            {
                Cancel();
                e.Handled = true;
            }
        }), handledEventsToo: false);
    }

    /// <summary>Takes hold of the item in a place. With fewer than two items there is nothing to reorder.</summary>
    /// <param name="at">Where the pointer is, measured from the list's corner.</param>
    public bool Press(int index, Point at)
    {
        Cancel();
        if (index < 0 || _list.Children.Count < 2 || _list.Children[index] is not IReorderItem)
        {
            return false;
        }

        _press++;
        _pressed = index;
        _pressedAt = at;
        return true;
    }

    /// <summary>Follows the pointer: the press becomes a drag once it has moved far enough.</summary>
    public void Move(Point at)
    {
        if (!IsActive)
        {
            return;
        }

        var along = _horizontal ? at.X - _pressedAt.X : at.Y - _pressedAt.Y;
        var across = _horizontal ? at.Y - _pressedAt.Y : at.X - _pressedAt.X;
        if (!_dragging)
        {
            if (Math.Sqrt((along * along) + (across * across)) < StartDistance || !Begin())
            {
                return;
            }
        }

        // The item stays by the list: a little past its ends at most, and near its line.
        var first = _starts[0];
        var end = _starts[^1] + _lengths[^1];
        along = Math.Clamp(along, first - Overhang - _starts[_pressed], end + Overhang - _lengths[_pressed] - _starts[_pressed]);
        across = Math.Clamp(across, -_acrossLimit, _acrossLimit);

        _target = ReorderLayout.Target(_lengths, _spacing, _pressed, along);
        _wanted = ReorderLayout.Shifts(_lengths, _spacing, _pressed, _target);

        // The dragged item waits where it will land, and the part of it that is lifted follows the pointer.
        var landing = _wanted[_pressed];
        _shown[_pressed] = landing;
        Place(_items[_pressed], landing, 0);
        Place(((IReorderItem)_items[_pressed]).Lifted, along - landing, across);
        PlaceSlot(landing);
        if (!BlinkBeat.Allowed)
        {
            Settle(1);
        }
    }

    /// <summary>Lets go: a drag reports the new place, a press that never moved reports itself.</summary>
    public void Release()
    {
        if (!IsActive)
        {
            return;
        }

        var (from, to, dragged) = (_pressed, _target, _dragging);
        Reset();
        if (!dragged)
        {
            Pressed?.Invoke();
        }
        else if (to != from)
        {
            Moved?.Invoke(from, to);
        }
    }

    /// <summary>Gives the drag up and puts everything back where it was.</summary>
    public void Cancel()
    {
        if (IsActive)
        {
            Reset();
        }
    }

    /// <summary>
    /// Drags the item in one place to another as a hand would, without one: it is picked up,
    /// carried over, held for a while so that a picture can be taken, and let go
    /// (<c>--drag-clock</c>). To its own place, it is pressed and let go where it is.
    /// </summary>
    /// <param name="nudge">How far from its landing place the item is held, so the place shows under it.</param>
    public void Rehearse(int from, int to, Point nudge)
    {
        if (from < 0 || to < 0 || from >= _list.Children.Count || to >= _list.Children.Count)
        {
            return;
        }

        var items = _list.Children.Cast<FrameworkElement>().ToArray();
        var lengths = items.Select(Length).ToArray();
        var travel = ReorderLayout.Shifts(lengths, _spacing, from, to)[from];
        var start = Middle(items[from]);
        var goal = _horizontal
            ? new Point(start.X + travel + nudge.X, start.Y + nudge.Y)
            : new Point(start.X + nudge.X, start.Y + travel + nudge.Y);

        const int Steps = 20;
        const int HoldSteps = 100;
        var step = 0;
        if (!Press(from, start))
        {
            return;
        }

        if (from == to)
        {
            Release();
            return;
        }

        _rehearsal?.Stop();
        _rehearsal = _list.DispatcherQueue.CreateTimer();
        _rehearsal.Interval = TimeSpan.FromMilliseconds(30);
        _rehearsal.OnTick(() =>
        {
            step++;
            if (step <= Steps)
            {
                var part = (double)step / Steps;
                Move(new Point(start.X + ((goal.X - start.X) * part), start.Y + ((goal.Y - start.Y) * part)));
            }
            else if (step >= Steps + HoldSteps)
            {
                _rehearsal?.Stop();
                _rehearsal = null;
                Release();
            }
        });
        _rehearsal.Start();
    }

    private bool Begin()
    {
        _items = _list.Children.Cast<FrameworkElement>().ToArray();
        if (_pressed >= _items.Length || _items.Any(static item => item.ActualWidth <= 0))
        {
            Reset();
            return false;
        }

        _lengths = _items.Select(Length).ToArray();
        _starts = _items.Select(item => (double)(_horizontal ? item.ActualOffset.X : item.ActualOffset.Y)).ToArray();
        _shown = new double[_items.Length];
        _wanted = new double[_items.Length];
        _target = _pressed;
        _dragging = true;

        var dragged = _items[_pressed];
        Canvas.SetZIndex(dragged, 1);
        ((IReorderItem)dragged).ShowLifted(true);
        _slot.Visibility = Visibility.Visible;
        _frameClock.Restart();
        CompositionTarget.Rendering += OnFrame;
        return true;
    }

    private void Reset()
    {
        _rehearsal?.Stop();
        _rehearsal = null;
        if (_dragging)
        {
            CompositionTarget.Rendering -= OnFrame;
            _slot.Visibility = Visibility.Collapsed;
            foreach (var item in _items)
            {
                item.RenderTransform = null;
                Canvas.SetZIndex(item, 0);
                if (item is IReorderItem liftable)
                {
                    liftable.Lifted.RenderTransform = null;
                    liftable.ShowLifted(false);
                }
            }
        }

        _press++;
        _pressed = -1;
        _dragging = false;
        _items = [];
    }

    // The others glide to where they are wanted; the dragged one is placed as the pointer moves.
    private void OnFrame(object? sender, object e)
    {
        var elapsed = _frameClock.Elapsed.TotalMilliseconds;
        _frameClock.Restart();
        Settle(1 - Math.Exp(-elapsed / SettleMilliseconds));
    }

    private void Settle(double part)
    {
        for (var i = 0; i < _items.Length; i++)
        {
            if (i == _pressed || _shown[i] == _wanted[i])
            {
                continue;
            }

            var next = _shown[i] + ((_wanted[i] - _shown[i]) * part);
            _shown[i] = Math.Abs(_wanted[i] - next) < 0.5 ? _wanted[i] : next;
            Place(_items[i], _shown[i], 0);
        }
    }

    private void Place(FrameworkElement element, double along, double across)
    {
        if (element.RenderTransform is not TranslateTransform move)
        {
            element.RenderTransform = move = new TranslateTransform();
        }

        move.X = _horizontal ? along : across;
        move.Y = _horizontal ? across : along;
    }

    private void PlaceSlot(double landing)
    {
        var item = _items[_pressed];
        _slot.Width = item.ActualWidth + _slotReach.Left + _slotReach.Right;
        _slot.Height = item.ActualHeight + _slotReach.Top + _slotReach.Bottom;
        Canvas.SetLeft(_slot, item.ActualOffset.X - _slotReach.Left + (_horizontal ? landing : 0));
        Canvas.SetTop(_slot, item.ActualOffset.Y - _slotReach.Top + (_horizontal ? 0 : landing));
    }

    private double Length(FrameworkElement item) => _horizontal ? item.ActualWidth : item.ActualHeight;

    private static Point Middle(FrameworkElement item) =>
        new(item.ActualOffset.X + (item.ActualWidth / 2), item.ActualOffset.Y + (item.ActualHeight / 2));
}
