namespace SnipLite;

internal static class AspectRatios
{
    internal static readonly Size[] Presets = [new(1, 1), new(4, 3), new(3, 2), new(16, 9), new(5, 4), new(3, 4), new(2, 3), new(9, 16), new(4, 5)];

    internal static Size Constrain(Size size, Size ratio, Size limit, bool useHeight)
    {
        if (ratio.IsEmpty) return size;
        double factor = useHeight ? size.Height / (double)ratio.Height : size.Width / (double)ratio.Width;
        factor = Math.Min(factor, Math.Min(limit.Width / (double)ratio.Width, limit.Height / (double)ratio.Height));
        return new Size(Math.Max(1, (int)Math.Round(factor * ratio.Width, MidpointRounding.AwayFromZero)),
            Math.Max(1, (int)Math.Round(factor * ratio.Height, MidpointRounding.AwayFromZero)));
    }

    internal static Rectangle Resize(Rectangle limits, Rectangle start, int handle, int dx, int dy, Size ratio, bool constrain)
    {
        if (dx == 0 && dy == 0) return start;
        var aspect = ratio.IsEmpty ? (float?)null : ratio.Width / (float)ratio.Height;
        var box = AnnotationGeometry.Resize(limits, start, handle, dx, dy, aspect.HasValue || constrain,
            preserveRatio: true, fixedRatio: aspect, minimum: 1);
        var width = Math.Clamp((int)Math.Round(box.Width), 1, limits.Width);
        var height = Math.Clamp((int)Math.Round(box.Height), 1, limits.Height);
        var x = handle is 0 or 3 or 5 ? start.Right - width : (int)Math.Round(box.X);
        var y = handle is 0 or 1 or 2 ? start.Bottom - height : (int)Math.Round(box.Y);
        return new Rectangle(Math.Clamp(x, limits.Left, limits.Right - width),
            Math.Clamp(y, limits.Top, limits.Bottom - height), width, height);
    }
}
