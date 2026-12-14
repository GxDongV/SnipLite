using System.Drawing.Drawing2D;

namespace SnipLite;

internal static class MagnifierReticle
{
    public static void Draw(Graphics graphics, Rectangle lens, Rectangle pixel, Color accent)
    {
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.PixelOffsetMode = PixelOffsetMode.None;
        // One magnified source pixel wide. Keep the entire sampled cell untouched.
        using var brush = new SolidBrush(Color.FromArgb(88, accent));
        graphics.FillRectangle(brush, lens.Left, pixel.Top, pixel.Left - lens.Left, pixel.Height);
        graphics.FillRectangle(brush, pixel.Right, pixel.Top, lens.Right - pixel.Right, pixel.Height);
        graphics.FillRectangle(brush, pixel.Left, lens.Top, pixel.Width, pixel.Top - lens.Top);
        graphics.FillRectangle(brush, pixel.Left, pixel.Bottom, pixel.Width, lens.Bottom - pixel.Bottom);
        graphics.Restore(state);
    }
}
