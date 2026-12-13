namespace SnipLite.Plugins;

/// <summary>All coordinates are original image pixels. Right and bottom are exclusive.</summary>
internal sealed class CropSelection(Rectangle image)
{
    internal Rectangle Image { get; } = image;
    internal Rectangle Bounds { get; private set; } = image;
    internal Size Ratio { get; private set; }
    internal bool Changed => Bounds != Image;

    internal void SetRatio(Size ratio)
    {
        Ratio = ratio;
        if (ratio.IsEmpty) return;
        var scale = Math.Min(Image.Width / (double)ratio.Width, Image.Height / (double)ratio.Height);
        SetSize(new Size(Math.Max(1, (int)Math.Round(scale * ratio.Width)),
            Math.Max(1, (int)Math.Round(scale * ratio.Height))));
    }

    internal void SetSize(Size size)
    {
        var x = Bounds.X + (Bounds.Width - size.Width) / 2;
        var y = Bounds.Y + (Bounds.Height - size.Height) / 2;
        Bounds = new Rectangle(Math.Clamp(x, Image.Left, Image.Right - size.Width),
            Math.Clamp(y, Image.Top, Image.Bottom - size.Height), size.Width, size.Height);
    }

    internal void Move(Rectangle start, int dx, int dy) =>
        Bounds = new Rectangle(Point.Round(AnnotationGeometry.Location(Image, start, dx, dy)), start.Size);

    internal void Resize(Rectangle start, int handle, int dx, int dy, bool shift)
    {
        if (dx == 0 && dy == 0) { Bounds = start; return; }
        var aspect = Ratio.IsEmpty ? (float?)null : Ratio.Width / (float)Ratio.Height;
        var box = AnnotationGeometry.Resize(Image, start, handle, dx, dy, aspect.HasValue || shift,
            preserveRatio: true, fixedRatio: aspect, minimum: 1);
        var width = Math.Clamp((int)Math.Round(box.Width), 1, Image.Width);
        var height = Math.Clamp((int)Math.Round(box.Height), 1, Image.Height);
        var x = handle is 0 or 3 or 5 ? start.Right - width : (int)Math.Round(box.X);
        var y = handle is 0 or 1 or 2 ? start.Bottom - height : (int)Math.Round(box.Y);
        Bounds = new Rectangle(Math.Clamp(x, Image.Left, Image.Right - width),
            Math.Clamp(y, Image.Top, Image.Bottom - height), width, height);
    }

    internal void DrawFrom(Point anchor, Point point, bool shift)
    {
        var dx = point.X - anchor.X;
        var dy = point.Y - anchor.Y;
        var ratio = Ratio.IsEmpty && shift ? new Size(1, 1) : Ratio;
        var left = dx < 0 || anchor.X == Image.Right;
        var top = dy < 0 || anchor.Y == Image.Bottom;
        var maxWidth = left ? anchor.X - Image.Left : Image.Right - anchor.X;
        var maxHeight = top ? anchor.Y - Image.Top : Image.Bottom - anchor.Y;
        var width = Math.Max(1, Math.Abs(dx));
        var height = Math.Max(1, Math.Abs(dy));
        if (!ratio.IsEmpty)
        {
            var scale = Math.Min(Math.Max(width / (double)ratio.Width, height / (double)ratio.Height),
                Math.Min(maxWidth / (double)ratio.Width, maxHeight / (double)ratio.Height));
            width = Math.Max(1, (int)Math.Round(ratio.Width * scale));
            height = Math.Max(1, (int)Math.Round(ratio.Height * scale));
        }
        Bounds = new Rectangle(left ? anchor.X - width : anchor.X, top ? anchor.Y - height : anchor.Y, width, height);
    }

    internal Rectangle Project(Rectangle view)
    {
        int X(int x) => view.X + (int)Math.Round((x - Image.X) * (double)view.Width / Image.Width);
        int Y(int y) => view.Y + (int)Math.Round((y - Image.Y) * (double)view.Height / Image.Height);
        return Rectangle.FromLTRB(X(Bounds.Left), Y(Bounds.Top),
            Math.Max(X(Bounds.Left) + 1, X(Bounds.Right)), Math.Max(Y(Bounds.Top) + 1, Y(Bounds.Bottom)));
    }
}
