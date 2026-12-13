using System.Buffers;
using System.Drawing.Drawing2D;
using System.Numerics;
using System.Runtime.InteropServices;

namespace SnipLite;

internal static class StrokePath
{
    internal const int Radius = 26;

    // Keep the input samples intact for editing and undo.
    internal static void AddTo(GraphicsPath path, List<Point> samples)
    {
        var points = CollectionsMarshal.AsSpan(samples);
        if (points.Length < 2) return;
        var capacity = points.Length * 2;
        PointF[]? rented = null;
        Span<PointF> output = capacity <= 256 ? stackalloc PointF[capacity] : (rented = ArrayPool<PointF>.Shared.Rent(capacity));
        try
        {
            var count = Smooth(points, output);
            path.AddLines(output[..count]);
        }
        finally
        {
            if (rented is not null) ArrayPool<PointF>.Shared.Return(rented);
        }
    }

    internal static int Smooth(ReadOnlySpan<Point> points, Span<PointF> output)
    {
        if (points.IsEmpty) return 0;
        output[0] = points[0];
        if (points.Length == 1) return 1;
        var count = 1;
        var previous = Vector(points[0]);
        var current = Filter(points, 1);
        for (var i = 1; i < points.Length - 1; i++)
        {
            var p = current;
            var incoming = p - previous;
            previous = current;
            current = Filter(points, i + 1);
            var outgoing = current - p;
            var a = incoming.Length();
            var b = outgoing.Length();
            var dot = Vector2.Dot(incoming, outgoing);
            // Keep straight runs, duplicate points, reversals and deliberate corners.
            if (dot <= .35f * a * b || dot >= .99999f * a * b)
            {
                output[count++] = (PointF)p;
                continue;
            }

            // Cut equally on both sides despite uneven sampling. Limit the distance
            // from the original vertex to the new segment to one image pixel.
            var cosine = dot / (a * b);
            var weight = Math.Clamp((cosine - .35f) / .35f, 0, 1);
            var budget = Math.Max(0, 1 - Vector2.Distance(p, Vector(points[i])));
            var distance = weight * Math.Min(.25f * Math.Min(a, b), budget / MathF.Sqrt((1 - cosine) / 2));
            if (distance < .001f)
            {
                output[count++] = (PointF)p;
                continue;
            }
            output[count++] = (PointF)(p - incoming * (distance / a));
            output[count++] = (PointF)(p + outgoing * (distance / b));
        }
        output[count++] = points[^1];
        return count;
    }

    private static Vector2 Vector(Point point) => new(point.X, point.Y);

    // Sample at equal distances along the stroke so a burst of closely spaced mouse
    // events has no more influence than a sparse segment of the same length.
    private static Vector2 Filter(ReadOnlySpan<Point> points, int index)
    {
        var center = Vector(points[index]);
        if (index == points.Length - 1) return center;
        var incoming = center - Vector(points[index - 1]);
        var outgoing = Vector(points[index + 1]) - center;
        if (Math.Min(incoming.Length(), outgoing.Length()) >= Radius || incoming == Vector2.Zero || outgoing == Vector2.Zero)
            return center;
        var left = index;
        var right = index;
        float before = 0, after = 0, weight = 0;
        var sum = Vector2.Zero;
        for (var distance = 1; distance <= Radius; distance += 2)
        {
            if (!Advance(points, -1, distance, ref left, ref before, out var a) ||
                !Advance(points, 1, distance, ref right, ref after, out var b)) break;
            var delta = (a + b) * .5f - center;
            var deviation = delta.Length();
            // Give broad, shallow runs a wide smoothing window. Shorten it for
            // writing and tight curves, and keep true corners anchored.
            if (deviation >= 2.5f)
            {
                if (distance <= 5) return center;
                break;
            }
            var w = (Radius - distance) * Math.Min(1, 2.5f - deviation);
            sum += delta * w;
            weight += w;
        }
        if (weight == 0 || (before + after == 0 && Vector2.Dot(incoming, outgoing) <= 0)) return center;
        return center + sum / Math.Max(weight, sum.Length());
    }

    private static bool Advance(ReadOnlySpan<Point> points, int step, int distance, ref int index, ref float traveled, out Vector2 point)
    {
        while ((uint)(index + step) < points.Length)
        {
            var start = Vector(points[index]);
            var end = Vector(points[index + step]);
            var length = Vector2.Distance(start, end);
            if (length > 0 && traveled + length >= distance)
            {
                point = Vector2.Lerp(start, end, (distance - traveled) / length);
                return true;
            }
            traveled += length;
            index += step;
        }
        point = default;
        return false;
    }
}
