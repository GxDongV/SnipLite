using SnipLite;
using Sample = SnipLite.StrokeSampler.Sample;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void CheckStrokeSmoothing()
    {
        static PointF[] Smooth(params Point[] points)
        {
            var output = new PointF[points.Length * 2];
            return output[..StrokePath.Smooth(points, output)];
        }

        Point[] corners = [new(5, 7), new(30, 7), new(30, 20), new(30, 20), new(30, 7)];
        Check(Smooth(corners).SequenceEqual(corners.Select(p => (PointF)p)), "corners, pauses and reversals are untouched");
        var turn = Smooth(new(0, 0), new(80, 0), new(160, 60));
        Check(turn.Length == 4 && turn[0] == PointF.Empty && turn[^1] == new PointF(160, 60), "smooth a turn without moving the endpoints");
        var x = (turn[1].X + turn[2].X) / 2 - 80;
        var y = (turn[1].Y + turn[2].Y) / 2;
        Check(x * x + y * y is > 0 and <= 1.0001f, "corner displacement limited to one pixel even on sparse strokes");

        // Replay a near-horizontal two-pixel step and its vertical counterpart.
        foreach (var vertical in new[] { false, true })
        {
            Point SampleAt(int n) => vertical ? new Point(n < 25 ? 0 : 2, n * 2) : new Point(n * 2, n < 25 ? 0 : 2);
            var steps = Enumerable.Range(0, 51).Select(SampleAt).ToArray();
            var filtered = Smooth(steps);
            var values = filtered.Select(p => vertical ? p.X : p.Y).ToArray();
            Check(values[0] == 0 && values[^1] == 2 && values.All(value => value >= 0 && value <= 2),
                "a shallow step keeps its overall rise without overshoot");
            Check(values.Zip(values.Skip(1), (a, b) => Math.Abs(b - a)).Max() < .35f,
                "spread a two-pixel step across neighboring samples");
            Check(values.Count(value => value > .1f && value < 1.9f) >= 10,
                "a slow diagonal transitions gradually");
        }

        // First 12 coordinates from a 91-point semicircle recorded in the capture overlay.
        Point[] arc = [new(-194, 0), new(-194, -7), new(-194, -14), new(-193, -20), new(-192, -27),
            new(-191, -34), new(-190, -40), new(-188, -47), new(-186, -53), new(-185, -60), new(-182, -66), new(-180, -73)];
        var smooth = Smooth(arc);
        Check(smooth.Length > arc.Length && smooth[0] == arc[0] && smooth[^1] == arc[^1], "sampled arc keeps its tips");
        var marker = new MarkerShape { Points = [.. arc] };
        using var path = new System.Drawing.Drawing2D.GraphicsPath();
        marker.AddCenterline(path);
        Check(path.PathPoints.SequenceEqual(smooth) && marker.Points.SequenceEqual(arc), "marker shares smoothing and retains raw samples");
        path.Reset();
        new EraserShape { Points = [.. arc] }.AddCenterline(path);
        Check(path.PathPoints.SequenceEqual(arc.Select(p => (PointF)p)), "eraser geometry stays exact");
        var pen = new PenShape { Points = [.. arc] };
        using var preview = new Bitmap(220, 120);
        using var output = new Bitmap(220, 120);
        var crop = new Rectangle(-210, -100, 220, 120);
        AnnotationRenderer.RenderLayer(preview, crop, preview, [], pen);
        AnnotationRenderer.RenderLayer(output, crop, output, [pen.Clone()]);
        Check(Enumerable.Range(0, 120).All(row => Enumerable.Range(0, 220).All(col =>
            preview.GetPixel(col, row) == output.GetPixel(col, row))), "same samples render identically before and after commit");
    }

    private static void StrokeSampling()
    {
        CheckStrokeSmoothing();
        var sampler = new StrokeSampler();
        sampler.Reset(new Point(-8, -16), 50);
        Sample[] history = [new(12, 14, 54), new(6, 8, 52), new(65534, 65535, 50), new(-8, -16, 49), new(100, 90, 45)];
        var batch = sampler.Between(new Point(12, 14), 54, history);
        Check(batch.Length == 2 && batch[1].Position == new Point(-2, -1) && batch[0].Position == new Point(6, 8),
            "include same-tick moves after press, decode negative monitor positions and exclude older strokes");
        Check(sampler.Between(new Point(12, 14), 55, history).IsEmpty, "a repeated message does not replay points");
        Sample[] loop = [new(12, 14, 60), new(11, 12, 57), new(12, 14, 56), new(10, 5, 54), .. history];
        Check(sampler.Between(new Point(12, 14), 58, loop).Length == 1, "ignore future moves through the same position");
        Check(sampler.Between(new Point(12, 14), 60, loop).Length == 1, "preserve a loop back to the last coordinate");
        Check(sampler.Between(new Point(7, 8), 61, []).IsEmpty, "empty OS history falls back to the current event");
        sampler.Reset(Point.Empty, int.MaxValue - 1);
        Sample[] wrapped = [new(6, 8, int.MinValue), new(3, 4, int.MaxValue), new(0, 0, int.MaxValue - 1)];
        Check(sampler.Between(new Point(6, 8), int.MinValue, wrapped).Length == 1, "time stamp rollover");
        sampler.Reset(Point.Empty, 90);
        Sample[] full = Enumerable.Range(1, 64).Reverse().Select(i => new Sample(i, i, i + 90)).ToArray();
        Check(sampler.Between(new Point(64, 64), 155, full).Length == 63, "recover available tail when history overflows");
        Check(!StrokeSampler.Supports(new MarkerShape { Rectangular = true }) && !StrokeSampler.Supports(new EraserShape())
            && !StrokeSampler.Supports(new MosaicShape()), "region effects do not replay input");

        var display = Screen.PrimaryScreen!.Bounds;
        var crop = new Rectangle(60, 50, 620, 450);
        using var form = new CaptureForm(display, CaptureMode.Snip, new AppSettings
        {
            ShowCrosshair = false, DetectElements = false, DetectWindows = false
        }, crop);
        form.Show();
        Application.DoEvents();
        var type = typeof(CaptureForm);
        void Mouse(string method, int x, int y) => type.GetMethod(method, CaptureMembers)!
            .Invoke(form, [new MouseEventArgs(MouseButtons.Left, 1, x, y, 0)]);
        var shapes = (List<Shape>)type.GetField("_shapes", CaptureMembers)!.GetValue(form)!;
        shapes.Add(new RectShape { Rect = new Rectangle(200, 120, 150, 250), Fill = true, Color = Color.Teal });
        using var canvas = new Bitmap(crop.Right + 1, crop.Bottom + 1);
        void Paint(Rectangle clip)
        {
            using var graphics = Graphics.FromImage(canvas);
            graphics.SetClip(clip);
            using var args = new PaintEventArgs(graphics, clip);
            type.GetMethod("OnPaint", CaptureMembers)!.Invoke(form, [args]);
        }
        var dirty = Rectangle.Empty;
        form.Invalidated += (_, e) => dirty = dirty.IsEmpty ? e.InvalidRect : Rectangle.Union(dirty, e.InvalidRect);
        foreach (var (tool, y) in new[] { ("pen", 180), ("marker", 305) })
        {
            type.GetMethod("Command", CaptureMembers)!.Invoke(form, [tool]);
            if (tool == "marker") type.GetMethod("Command", CaptureMembers)!.Invoke(form, ["modebrush"]);
            Mouse("OnMouseDown", 160, y);
            Paint(crop);
            foreach (var p in new[] { new Point(210, y + 15), new Point(260, y + 34), new Point(313, y - 10) })
            {
                dirty = Rectangle.Empty;
                Mouse("OnMouseMove", p.X, p.Y);
                Check(dirty.Width is > 0 and < 150 && dirty.Contains(p), "invalidate only the new stroke segment");
                Paint(dirty);
            }
            using var partial = (Bitmap)canvas.Clone();
            Paint(crop);
            bool same = true;
            for (var x = 135; x < 340; x++)
            for (var row = y - 35; row < y + 60; row++)
                if (partial.GetPixel(x, row) != canvas.GetPixel(x, row)) same = false;
            Check(same, $"{tool} partial preview equals a full repaint over other annotations");
            Mouse("OnMouseUp", 314, y - 10);
            var points = shapes[^1] is PenShape pen ? pen.Points : ((MarkerShape)shapes[^1]).Points;
            Check(points[^1] == new Point(314, y - 10), "commit the exact mouse-up location");
            Paint(crop);
        }
    }
}
