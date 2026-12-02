using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace SwewolfFileExplorer.Views;

/// <summary>
/// The panel of the tab strip: the tabs sit side by side at their natural width; when they do not fit they shrink evenly (the long ones
/// first) down to <see cref="MinTabWidth"/>, and when even that is too much the strip scrolls sideways (<see cref="ScrollBy"/>,
/// <see cref="EnsureVisible"/>). The window reads <see cref="MinTotal"/>, <see cref="IsOverflowing"/> and <see cref="CanScrollLeft"/> /
/// <see cref="CanScrollRight"/> through <see cref="StateChanged"/> (raised later, never inside measure or arrange).
/// Added 2026-12-01 (the user: tabs must stay reachable when many are open).
/// </summary>
public class TabStripPanel : Panel
{
    public const double MinTabWidth = 110;

    private double[] _natural = Array.Empty<double>();
    private double[] _lefts = Array.Empty<double>();
    private double[] _widths = Array.Empty<double>();
    private double _offset;
    private double _viewport;
    private double _usedTotal;
    private (double Min, bool Over, bool Left, bool Right) _reported = (-1, false, false, false);
    private bool _notifyQueued;
    private UIElement? _keepVisible;   // the active tab: stays in view through every layout until the user scrolls by hand

    /// <summary>The sum of the tabs' widths when every tab is as narrow as it may be: the strip overflows when this is more than the room.</summary>
    public double MinTotal { get; private set; }

    public bool IsOverflowing => _usedTotal > _viewport + 0.5;
    public bool CanScrollLeft => _offset > 0.5;
    public bool CanScrollRight => IsOverflowing && _offset < _usedTotal - _viewport - 0.5;

    public event EventHandler? StateChanged;

    protected override Size MeasureOverride(Size available)
    {
        int n = InternalChildren.Count;
        _natural = new double[n];
        double height = 0, total = 0, min = 0;
        for (int i = 0; i < n; i++)
        {
            var child = InternalChildren[i];
            child.Measure(new Size(double.PositiveInfinity, available.Height));
            _natural[i] = child.DesiredSize.Width;
            height = Math.Max(height, child.DesiredSize.Height);
            total += _natural[i];
            min += Math.Min(_natural[i], MinTabWidth);
        }
        MinTotal = min;

        _viewport = double.IsInfinity(available.Width) ? total : available.Width;
        _widths = Shrink(_natural, total, _viewport);

        _usedTotal = _widths.Sum();
        // Only a tab that really is made narrower is measured again with a limit. A tab at its natural width stays measured at "no limit":
        // measured with a limit its text would be cut off at the OLD width when the title changes (the text block measures to the same
        // size, so nobody tells this panel that the tab has grown) - the tab names were cut after a navigation.
        for (int i = 0; i < n; i++)
            if (_widths[i] < _natural[i] - 0.5)
                InternalChildren[i].Measure(new Size(_widths[i], available.Height));

        return new Size(Math.Min(_usedTotal, _viewport), height);
    }

    /// <summary>Gives every tab its natural width, or when they do not fit a common upper limit (not below the minimum) so that they do.</summary>
    private static double[] Shrink(double[] natural, double total, double room)
    {
        var w = (double[])natural.Clone();
        if (total <= room || natural.Length == 0) return w;

        double cap = Math.Max(MinTabWidth, room / natural.Length);
        // The short tabs keep their width, so the long ones may be a little wider than room / n: raise the cap until the sum fits.
        for (int pass = 0; pass < 30; pass++)
        {
            double fixedSum = 0; int free = 0;
            foreach (var x in natural) { if (x <= cap) fixedSum += x; else free++; }
            if (free == 0) break;
            double next = Math.Max(MinTabWidth, (room - fixedSum) / free);
            if (Math.Abs(next - cap) < 0.1) { cap = next; break; }
            cap = next;
        }
        for (int i = 0; i < w.Length; i++) w[i] = Math.Min(natural[i], cap);
        return w;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int n = InternalChildren.Count;
        _lefts = new double[n];
        double max = Math.Max(0, _usedTotal - finalSize.Width);
        _viewport = finalSize.Width;

        double x = 0;
        for (int i = 0; i < n; i++)
        {
            _lefts[i] = x;
            x += i < _widths.Length ? _widths[i] : InternalChildren[i].DesiredSize.Width;
        }

        int keep = _keepVisible == null ? -1 : InternalChildren.IndexOf(_keepVisible);
        if (keep >= 0 && keep < _widths.Length)
        {
            double left = _lefts[keep], right = left + _widths[keep];
            if (left < _offset) _offset = left;
            else if (right > _offset + _viewport) _offset = right - _viewport;
        }
        _offset = Math.Min(Math.Max(0, _offset), max);

        for (int i = 0; i < n; i++)
        {
            double w = i < _widths.Length ? _widths[i] : InternalChildren[i].DesiredSize.Width;
            InternalChildren[i].Arrange(new Rect(_lefts[i] - _offset, 0, w, finalSize.Height));
        }
        QueueNotify();
        return finalSize;
    }

    public TabStripPanel() { ClipToBounds = true; }

    /// <summary>Scrolls sideways by this many pixels (positive = to the right).</summary>
    public void ScrollBy(double delta)
    {
        _keepVisible = null;   // the user scrolls by hand now
        double max = Math.Max(0, _usedTotal - _viewport);
        double next = Math.Min(Math.Max(0, _offset + delta), max);
        if (Math.Abs(next - _offset) < 0.1) return;
        _offset = next;
        InvalidateArrange();
    }

    /// <summary>Keeps this tab fully inside the strip, now and after every later layout, until the user scrolls by hand.</summary>
    public void EnsureVisible(UIElement child)
    {
        _keepVisible = child;
        InvalidateArrange();
    }

    private void QueueNotify()
    {
        var now = (MinTotal, IsOverflowing, CanScrollLeft, CanScrollRight);
        if (now == _reported || _notifyQueued) return;
        _notifyQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            _notifyQueued = false;
            _reported = (MinTotal, IsOverflowing, CanScrollLeft, CanScrollRight);
            StateChanged?.Invoke(this, EventArgs.Empty);
        });
    }
}
