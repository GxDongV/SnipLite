using System.Drawing.Drawing2D;

namespace SnipLite;

internal static class FluentDrawing
{
    // A docked row spans the window. Only its interactive controls get rounded corners.
    internal static void DockedRow(Graphics graphics, Rectangle bounds)
    {
        var palette = AppTheme.Current;
        using var background = new SolidBrush(palette.Window);
        graphics.FillRectangle(background, bounds);
        using var separator = new Pen(palette.Border);
        graphics.DrawLine(separator, bounds.Left, bounds.Top, bounds.Right, bounds.Top);
        graphics.DrawLine(separator, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
    }

    public static void Toolbar(Graphics graphics, RectangleF bounds, float scale, float progress = 1)
    {
        if (progress < 1)
        {
            var inset = (1 - progress) * 4 * scale;
            bounds.Y += inset;
            bounds.Height -= inset;
        }
        var palette = AppTheme.Current;
        Surface(graphics, bounds, 8 * scale, palette.Card, palette.Border);
    }

    internal static Color ButtonSurface(Color normal, bool selected, bool hovered, bool pressed)
    {
        var palette = AppTheme.Current;
        return pressed || selected ? palette.AccentSoft : hovered ? palette.Hover : normal;
    }

    internal static void ToolbarGlyph(Graphics graphics, string id, Rectangle bounds, float scale, Color ink)
    {
        var size = 20 * scale;
        FluentIcons.Draw(graphics, id, new RectangleF(bounds.Left + (bounds.Width - size) / 2,
            bounds.Top + (bounds.Height - size) / 2, size, size), ink);
    }

    internal static void ToolbarButton(Graphics graphics, Rectangle bounds, float scale,
        bool selected, bool hovered, bool pressed, bool focused = false)
    {
        if (!selected && !hovered && !pressed && !focused) return;
        var palette = AppTheme.Current;
        var highlight = RectangleF.Inflate(bounds, -2 * scale, -2 * scale);
        Surface(graphics, highlight, 5 * scale, ButtonSurface(palette.Card, selected, hovered, pressed),
            focused ? palette.Accent : null);
    }

    internal static void InputSurface(Graphics graphics, Rectangle bounds, float scale, bool focused, bool hover, bool error = false)
    {
        var palette = AppTheme.Current;
        var edge = error ? palette.ErrorText : focused ? palette.Accent : hover ? palette.Muted : palette.Border;
        var radius = 5 * scale;
        Surface(graphics, bounds, radius, palette.Field, edge);
        if (!focused) return;
        using var line = new Pen(edge, Math.Max(1, 2 * scale));
        var y = bounds.Bottom - scale;
        graphics.DrawLine(line, bounds.Left + radius, y, bounds.Right - radius, y);
    }

    public static void Surface(Graphics graphics, RectangleF bounds, float radius, Color? fill, Color? border = null)
    {
        if (border.HasValue) bounds.Inflate(-.5f, -.5f);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        using var path = Rounded(bounds, radius);
        var smoothing = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            if (fill is Color surface)
            {
                using var brush = new SolidBrush(surface);
                graphics.FillPath(brush, path);
            }
            if (border is Color edge)
            {
                using var pen = new Pen(edge);
                graphics.DrawPath(pen, path);
            }
        }
        finally { graphics.SmoothingMode = smoothing; }
    }

    public static void ClipToRoundedBounds(Control control, float radius)
    {
        var bounds = control.ClientRectangle;
        if (bounds.Width < 2 || bounds.Height < 2)
        {
            control.Region = null;
            return;
        }

        using var path = Rounded(bounds, radius);
        control.Region = new Region(path);
    }

    public static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Max(1, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
