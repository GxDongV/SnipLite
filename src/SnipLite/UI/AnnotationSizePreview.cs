using System.Drawing.Drawing2D;

namespace SnipLite;

/// <summary>Transient canvas feedback only. Never part of the document or its export layer.</summary>
internal sealed class AnnotationSizePreview
{
    internal Rectangle? Popup { get; set; }

    internal void Draw(Graphics g, Control canvas, AnnotationBar bar, Rectangle area, float pixelScale,
        float zoomX = 1, float zoomY = 1)
    {
        if (Popup is not Rectangle popup || area.Width <= 0 || area.Height <= 0) return;
        var diameter = bar.ActiveWidth * pixelScale;
        var obstacle = canvas.RectangleToClient(popup);
        if (!bar.DockedOptions) obstacle = Rectangle.Union(obstacle, bar.Bounds);
        var center = Position(area, obstacle, diameter * zoomX, diameter * zoomY, bar.RowGap);
        var state = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.TranslateTransform(center.X, center.Y);
            g.ScaleTransform(zoomX, zoomY);
            if (bar.Tool == ToolKind.Step)
            {
                var step = (StepShape)bar.StartShape(Point.Empty, pixelScale);
                if (step.Numbered && bar.NumberEditor is { } editor) step.Number = editor.Value;
                step.Draw(g);
                return;
            }

            var color = bar.Tool switch
            {
                ToolKind.Marker => MarkerShape.Ink(bar.Color, bar.MarkerOpacity),
                // These effects have no ink of their own. Indicate only the affected area.
                ToolKind.Mosaic or ToolKind.Eraser => Color.FromArgb(120, AppTheme.AdaptAccent(bar.Accent)),
                _ => bar.Color
            };
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, -diameter / 2, -diameter / 2, diameter, diameter);
        }
        finally { g.Restore(state); }
    }

    internal static Point Position(Rectangle area, Rectangle obstacle, float width, float height, int gap)
    {
        var center = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
        var rx = (int)Math.Ceiling(width / 2);
        var ry = (int)Math.Ceiling(height / 2);
        obstacle.Inflate(rx + gap, ry + gap);
        if (!obstacle.Contains(center)) return center;

        // Prefer the nearest clear spot. Never shrink the sample for a small selection.
        var best = center;
        var distance = int.MaxValue;
        void Consider(int x, int y)
        {
            if (x - rx < area.Left || x + rx > area.Right || y - ry < area.Top || y + ry > area.Bottom) return;
            var d = Math.Abs(x - center.X) + Math.Abs(y - center.Y);
            if (d >= distance) return;
            distance = d;
            best = new Point(x, y);
        }
        Consider(center.X, obstacle.Top);
        Consider(center.X, obstacle.Bottom);
        Consider(obstacle.Left, center.Y);
        Consider(obstacle.Right, center.Y);
        return best;
    }
}
