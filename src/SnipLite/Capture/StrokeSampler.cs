using System.Runtime.InteropServices;

namespace SnipLite;

/// <summary>Recover coalesced mouse moves only between the endpoints of one freehand gesture.</summary>
internal sealed class StrokeSampler
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Sample(int x, int y, int time)
    {
        internal int X = x, Y = y, Time = time;
        private nuint _extra = 0;
        internal readonly Point Position => new((short)X, (short)Y);
    }

    [DllImport("user32.dll")]
    private static extern int GetMessageTime();

    [DllImport("user32.dll")]
    private static extern int GetMouseMovePointsEx(int size, in Sample point, [Out] Sample[] history, int count, int resolution);

    private readonly Sample[] _history = new Sample[64];
    private Point _previous;
    private int _time;
    private bool _matched;

    internal static bool Supports(Shape? shape) => shape is PenShape or MarkerShape { Mode: MarkerMode.Brush };

    internal void Begin(Point screen) => Reset(screen, GetMessageTime());

    internal void Reset(Point screen, int time)
    {
        _previous = screen;
        _time = time;
        _matched = false;
    }

    internal Rectangle Append(Shape shape, Control owner, Point client, Func<Point, Point> toImage, bool finish)
    {
        var now = GetMessageTime();
        var origin = (Size)owner.PointToScreen(Point.Empty);
        var screen = client + origin;
        // GMMP_USE_DISPLAY_POINTS expects unsigned 16-bit coordinates, including on left/top monitors.
        var query = new Sample(screen.X & 0xffff, screen.Y & 0xffff, 0);
        var count = GetMouseMovePointsEx(Marshal.SizeOf<Sample>(), query, _history, _history.Length, 1);
        var points = shape is PenShape pen ? pen.Points : ((MarkerShape)shape).Points;
        var start = points.Count - 1;
        var pending = Between(screen, now, _history.AsSpan(0, Math.Max(0, count)));
        for (var i = pending.Length - 1; i >= 0; i--)
            shape.DragTo(toImage(pending[i].Position - origin));

        var end = toImage(client);
        shape.DragTo(end);
        // Keep the exact release point even when the pen's two-pixel filter discarded it.
        if (finish && points.Count > 1 && points[^1] != end) points.Add(end);
        if (points.Count == start + 1) return Rectangle.Empty;
        // New samples can change the filtered tail and its neighboring joins.
        var from = start;
        var remaining = (float)StrokePath.Radius;
        while (from > 0 && remaining > 0)
        {
            var delta = points[from] - (Size)points[from - 1];
            remaining -= MathF.Sqrt((float)delta.X * delta.X + (float)delta.Y * delta.Y);
            if (remaining > 0) from--;
        }
        var damage = AnnotationGeometry.PointBounds(CollectionsMarshal.AsSpan(points)[Math.Max(0, from - 1)..]);
        var pad = (int)Math.Ceiling(shape.Width / 2) + 2;
        damage.Inflate(pad, pad);
        return damage;
    }

    // Windows returns newest first. Match both position and time so that crossing an
    // earlier part of the same stroke cannot replay it. Tick differences wrap at 32 bits.
    internal ReadOnlySpan<Sample> Between(Point screen, int now, ReadOnlySpan<Sample> history)
    {
        var first = 0;
        while (first < history.Length && (history[first].Position != screen || unchecked(history[first].Time - now) > 0))
            first++;
        if (first == history.Length || unchecked(history[first].Time - _time) < 0)
        {
            Reset(screen, now);
            return [];
        }

        var current = history[first];
        if (_matched && screen == _previous && current.Time == _time) return [];
        var end = first + 1;
        while (end < history.Length)
        {
            var sample = history[end];
            var elapsed = unchecked(sample.Time - _time);
            if (elapsed < 0 || (elapsed == 0 && sample.Position == _previous)) break;
            end++;
        }
        // A down event can share a clock tick with several moves. Only use that
        // tick when the original position provides a boundary for this gesture.
        if (!_matched && (end == history.Length || history[end].Position != _previous))
            while (end > first + 1 && history[end - 1].Time == _time) end--;
        _previous = screen;
        _time = current.Time;
        _matched = true;
        return history[(first + 1)..end];
    }
}
