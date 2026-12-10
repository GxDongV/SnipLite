using System.Drawing.Drawing2D;

namespace SnipLite;

internal static class MagnifierReticle
{
    public static void Draw(Graphics graphics, Rectangle lens, Rectangle pixel, Color sample)
    {
        var state = graphics.Save();
        graphics.SetClip(lens, CombineMode.Intersect);
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.PixelOffsetMode = PixelOffsetMode.None;
        using var pen = new Pen(LineColor(sample));
        graphics.DrawLine(pen, lens.Left, pixel.Top, lens.Right - 1, pixel.Top);
        graphics.DrawLine(pen, lens.Left, pixel.Bottom, lens.Right - 1, pixel.Bottom);
        graphics.DrawLine(pen, pixel.Left, lens.Top, pixel.Left, lens.Bottom - 1);
        graphics.DrawLine(pen, pixel.Right, lens.Top, pixel.Right, lens.Bottom - 1);
        graphics.Restore(state);
    }

    internal static Color LineColor(Color sample)
    {
        int Invert(int channel) => Math.Clamp(255 - channel, 28, 245);
        var inverse = Color.FromArgb(Invert(sample.R), Invert(sample.G), Invert(sample.B));
        var reference = Luminance(sample);
        double Contrast(Color color)
        {
            var other = Luminance(color);
            return (Math.Max(reference, other) + .05) / (Math.Min(reference, other) + .05);
        }
        if (Contrast(inverse) >= 3) return inverse;
        var light = Color.FromArgb(0xF4, 0xF7, 0xFA);
        var dark = Color.FromArgb(0x26, 0x35, 0x44);
        return Contrast(light) >= Contrast(dark) ? light : dark;
    }

    private static double Luminance(Color color)
    {
        double Linear(int channel)
        {
            var srgb = channel / 255d;
            return srgb <= .04045 ? srgb / 12.92 : Math.Pow((srgb + .055) / 1.055, 2.4);
        }
        return .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);
    }
}
