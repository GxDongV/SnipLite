using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace SnipLite;

internal static class AnnotationGeometry
{
    public static ToolKind Tool(Shape shape) => shape switch
    {
        RectShape => ToolKind.Rectangle,
        EllipseShape => ToolKind.Ellipse,
        StepShape => ToolKind.Step,
        ArrowShape => ToolKind.Arrow,
        PenShape => ToolKind.Pen,
        MarkerShape => ToolKind.Marker,
        MosaicShape => ToolKind.Mosaic,
        EraserShape => ToolKind.Eraser,
        TextShape => ToolKind.Text,
        _ => ToolKind.None
    };

    public static RectangleF Bounds(Shape shape, Graphics graphics) => shape switch
    {
        BoxShape box => box.Rect,
        StepShape step => step.Bounds,
        ArrowShape arrow => new Rectangle(Math.Min(arrow.Start.X, arrow.End.X), Math.Min(arrow.Start.Y, arrow.End.Y),
            Math.Max(1, Math.Abs(arrow.Start.X - arrow.End.X)), Math.Max(1, Math.Abs(arrow.Start.Y - arrow.End.Y))),
        PenShape pen => PointBounds(CollectionsMarshal.AsSpan(pen.Points)),
        MarkerShape { Mode: MarkerMode.Text } marker => marker.TextBounds,
        StrokeAreaShape { Rectangular: true } area => area.Rect,
        StrokeAreaShape brush => RectangleF.Inflate(PointBounds(CollectionsMarshal.AsSpan(brush.Points)), brush.Width / 2, brush.Width / 2),
        TextShape text => text.Bounds(graphics),
        _ => RectangleF.Empty
    };

    internal static Rectangle PointBounds(ReadOnlySpan<Point> points)
    {
        if (points.IsEmpty) return Rectangle.Empty;
        var left = points[0].X;
        var right = left;
        var top = points[0].Y;
        var bottom = top;
        foreach (var point in points)
        {
            left = Math.Min(left, point.X);
            right = Math.Max(right, point.X);
            top = Math.Min(top, point.Y);
            bottom = Math.Max(bottom, point.Y);
        }
        return new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
    }

    // A rectangular/elliptical mark has a known ink extent. Round out to tiles so
    // dragging a corner by one pixel does not allocate a new bitmap every frame.
    internal static Rectangle LayerBounds(Rectangle crop, List<Shape> shapes, Shape? current)
    {
        const int tile = 256;
        if ((long)crop.Width * crop.Height <= tile * tile) return crop;
        var ink = Rectangle.Empty;
        for (var i = 0; i < shapes.Count + (current is null ? 0 : 1); i++)
        {
            var shape = i < shapes.Count ? shapes[i] : current!;
            if (shape is not BoxShape box) return crop; // Text, arrows, effects and freehand can extend past their handles.
            var bounds = box.Rect;
            var margin = (int)Math.Ceiling(shape.Width / 2) + 2;
            bounds.Inflate(margin, margin);
            bounds.Intersect(crop);
            if (bounds.Width > 0 && bounds.Height > 0)
                ink = ink.IsEmpty ? bounds : Rectangle.Union(ink, bounds);
        }
        if (ink.IsEmpty) return crop;
        return Rectangle.FromLTRB(
            crop.Left + (ink.Left - crop.Left) / tile * tile,
            crop.Top + (ink.Top - crop.Top) / tile * tile,
            Math.Min(crop.Right, crop.Left + (ink.Right - crop.Left + tile - 1) / tile * tile),
            Math.Min(crop.Bottom, crop.Top + (ink.Bottom - crop.Top + tile - 1) / tile * tile));
    }

    public static bool Hit(Shape shape, Point point, float tolerance)
    {
        using var path = new GraphicsPath();
        var filled = shape.Fill;
        switch (shape)
        {
            case RectShape rectangle:
                path.AddRectangle(rectangle.Rect);
                break;
            case EllipseShape ellipse:
                path.AddEllipse(ellipse.Rect);
                break;
            case StepShape step:
                var half = step.Width / 2 + tolerance;
                var distance = new PointF(point.X - step.Center.X, point.Y - step.Center.Y);
                return step.Style == StepStyle.Circle
                    ? distance.X * distance.X + distance.Y * distance.Y <= half * half
                    : Math.Abs(distance.X) <= half && Math.Abs(distance.Y) <= half;
            case ArrowShape arrow:
                if (arrow.HitHead(point, tolerance)) return true;
                path.AddLine(arrow.Start, arrow.End);
                break;
            case PenShape { Points.Count: > 1 } pen:
                StrokePath.AddTo(path, pen.Points);
                break;
            case MarkerShape { TextRuns: { } runs }:
                return runs.Any(run => RectangleF.Inflate(run, tolerance, tolerance).Contains(point));
            case StrokeAreaShape { Rectangular: true } area:
                path.AddRectangle(area.Rect);
                filled = true;
                break;
            case StrokeAreaShape { Points.Count: > 1 } brush:
                brush.AddCenterline(path);
                break;
            case StrokeAreaShape { Points.Count: 1 } dot:
                var radius = dot.Width / 2 + tolerance;
                var dx = point.X - dot.Points[0].X;
                var dy = point.Y - dot.Points[0].Y;
                return dx * dx + dy * dy <= radius * radius;
            default:
                return false;
        }

        using var outline = new Pen(Color.Black, shape.Width + tolerance * 2)
        {
            LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round
        };
        return filled && path.IsVisible(point) || path.IsOutlineVisible(point, outline);
    }

    internal static int NearestHandle(IEnumerable<Point> handles, Point point, Func<Point, Rectangle> boundsFor, int tolerance)
    {
        var nearest = -1;
        var distance = int.MaxValue;
        var index = -1;
        foreach (var anchor in handles)
        {
            index++;
            var bounds = boundsFor(anchor);
            if (!Rectangle.Inflate(bounds, tolerance, tolerance).Contains(point)) continue;
            var dx = bounds.Left + bounds.Width / 2 - point.X;
            var dy = bounds.Top + bounds.Height / 2 - point.Y;
            var squared = dx * dx + dy * dy;
            if (squared >= distance) continue;
            distance = squared;
            nearest = index;
        }
        return nearest;
    }

    internal static Cursor ResizeCursor(int handle) => handle switch
    {
        0 or 7 => Cursors.SizeNWSE,
        1 or 6 => Cursors.SizeNS,
        2 or 5 => Cursors.SizeNESW,
        _ => Cursors.SizeWE
    };

    internal static IEnumerable<Point> Anchors(Rectangle r)
    {
        var cx = r.X + r.Width / 2;
        var cy = r.Y + r.Height / 2;

        yield return new Point(r.X, r.Y);
        yield return new Point(cx, r.Y);
        yield return new Point(r.Right, r.Y);
        yield return new Point(r.X, cy);
        yield return new Point(r.Right, cy);
        yield return new Point(r.X, r.Bottom);
        yield return new Point(cx, r.Bottom);
        yield return new Point(r.Right, r.Bottom);
    }

    internal static Point Square(Rectangle selection, Point anchor, Point point)
    {
        var dx = point.X - anchor.X;
        var dy = point.Y - anchor.Y;
        var horizontalRoom = dx < 0 ? anchor.X - selection.Left : selection.Right - anchor.X;
        var verticalRoom = dy < 0 ? anchor.Y - selection.Top : selection.Bottom - anchor.Y;
        var side = Math.Min(Math.Max(Math.Abs(dx), Math.Abs(dy)), Math.Min(horizontalRoom, verticalRoom));
        return new Point(anchor.X + (dx < 0 ? -side : side), anchor.Y + (dy < 0 ? -side : side));
    }

    internal static RectangleF Resize(Rectangle selection, RectangleF bounds, int handle, int dx, int dy, bool constrain, bool preserveRatio, float? fixedRatio = null, int minimum = 2)
    {
        var movesLeft = handle is 0 or 3 or 5;
        var movesRight = handle is 2 or 4 or 7;
        var movesTop = handle is 0 or 1 or 2;
        var movesBottom = handle is 5 or 6 or 7;
        var limits = RectangleF.Union(selection, bounds);
        var minWidth = Math.Min(minimum, bounds.Width);
        var minHeight = Math.Min(minimum, bounds.Height);
        var left = movesLeft ? Math.Clamp(bounds.Left + dx, limits.Left, bounds.Right - minWidth) : bounds.Left;
        var right = movesRight ? Math.Clamp(bounds.Right + dx, bounds.Left + minWidth, limits.Right) : bounds.Right;
        var top = movesTop ? Math.Clamp(bounds.Top + dy, limits.Top, bounds.Bottom - minHeight) : bounds.Top;
        var bottom = movesBottom ? Math.Clamp(bounds.Bottom + dy, bounds.Top + minHeight, limits.Bottom) : bounds.Bottom;
        if (!constrain) return RectangleF.FromLTRB(left, top, right, bottom);

        var horizontal = movesLeft || movesRight;
        var vertical = movesTop || movesBottom;
        var centerX = bounds.Left + bounds.Width / 2;
        var centerY = bounds.Top + bounds.Height / 2;
        var widthLimit = horizontal
            ? movesLeft ? right - limits.Left : limits.Right - left
            : 2 * Math.Min(centerX - limits.Left, limits.Right - centerX);
        var heightLimit = vertical
            ? movesTop ? bottom - limits.Top : limits.Bottom - top
            : 2 * Math.Min(centerY - limits.Top, limits.Bottom - centerY);
        var ratio = fixedRatio ?? (preserveRatio ? bounds.Width / bounds.Height : 1f);
        var heightFromWidth = (right - left) / ratio;
        var heightFromHeight = bottom - top;
        var requestedHeight = Math.Max(horizontal ? heightFromWidth : 0, vertical ? heightFromHeight : 0);
        if (preserveRatio)
        {
            var useWidth = horizontal && (!vertical || Math.Abs(heightFromWidth - bounds.Height) >= Math.Abs(heightFromHeight - bounds.Height));
            requestedHeight = Math.Max(useWidth ? heightFromWidth : heightFromHeight, Math.Max(minWidth / ratio, minHeight));
        }
        var height = Math.Min(requestedHeight, Math.Min(widthLimit / ratio, heightLimit));
        var width = height * ratio;

        // Corners pivot around the opposite corner. Edge handles keep the other axis centered.
        var resizedLeft = horizontal ? (movesLeft ? right - width : left) : MathF.Floor(centerX - width / 2);
        var resizedTop = vertical ? (movesTop ? bottom - height : top) : MathF.Floor(centerY - height / 2);
        return new RectangleF(resizedLeft, resizedTop, width, height);
    }

    internal static PointF Location(Rectangle selection, RectangleF bounds, int dx, int dy) => new(
        Math.Clamp(bounds.X + dx, Math.Min(bounds.X, selection.Left), Math.Max(bounds.X, selection.Right - bounds.Width)),
        Math.Clamp(bounds.Y + dy, Math.Min(bounds.Y, selection.Top), Math.Max(bounds.Y, selection.Bottom - bounds.Height)));

    public static void Transform(Shape target, Shape original, RectangleF from, RectangleF to)
    {
        Point Map(Point point) => new(
            (int)MathF.Round(to.Left + (point.X - from.Left) * to.Width / from.Width),
            (int)MathF.Round(to.Top + (point.Y - from.Top) * to.Height / from.Height));
        Rectangle MapRectangle(Rectangle rectangle) =>
            RectShape.Normalize(Map(rectangle.Location), Map(new Point(rectangle.Right, rectangle.Bottom)));

        switch (target)
        {
            case StepShape step:
                step.Center = Map(((StepShape)original).Center);
                step.Width = Math.Max(8, Math.Min(to.Width, to.Height));
                break;
            case BoxShape box:
                box.Rect = MapRectangle(((BoxShape)original).Rect);
                break;
            case ArrowShape arrow:
                var originalArrow = (ArrowShape)original;
                arrow.Start = Map(originalArrow.Start);
                arrow.End = Map(originalArrow.End);
                break;
            case PenShape pen:
                CopyPoints(pen.Points, ((PenShape)original).Points, Map);
                break;
            case MarkerShape marker when original is MarkerShape { TextRuns: { } runs }:
                var sx = to.Width / from.Width;
                var sy = to.Height / from.Height;
                marker.TextRuns = runs.Select(run => new RectangleF(
                    to.X + (run.X - from.X) * sx, to.Y + (run.Y - from.Y) * sy,
                    run.Width * sx, run.Height * sy)).ToArray();
                break;
            case StrokeAreaShape area:
                var originalArea = (StrokeAreaShape)original;
                area.Rect = MapRectangle(originalArea.Rect);
                CopyPoints(area.Points, originalArea.Points, Map);
                if (!area.Rectangular)
                    area.Width = Math.Max(1, originalArea.Width * Math.Min(to.Width / from.Width, to.Height / from.Height));
                break;
            case TextShape text:
                var originalText = (TextShape)original;
                text.At = Map(originalText.At);
                text.Scale = new SizeF(originalText.Scale.Width * to.Width / from.Width,
                    originalText.Scale.Height * to.Height / from.Height);
                break;
        }
    }

    private static void CopyPoints(List<Point> target, List<Point> source, Func<Point, Point> map)
    {
        for (var i = 0; i < source.Count; i++) target[i] = map(source[i]);
    }
}
