using System.Diagnostics;
using System.Drawing.Imaging;
using SnipLite;
using SnipLite.Plugin.Abstractions;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void ViewerRendering()
    {
        using var input = new PluginImage(new Bitmap(1000, 1100));
        using (var g = Graphics.FromImage(input.Image)) g.Clear(Color.SteelBlue);
        var host = new PluginHostServices(new AppSettings(), (_, _) => { });
        using var form = host.CreatePreview(input, "layers.png");
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-20000, -20000);
        form.Show();
        var view = Descendants(form).OfType<ZoomImageViewport>().Single();
        var tools = Descendants(form).OfType<ToolStrip>().Single();
        var shapes = (List<Shape>)form.GetType().GetField("_shapes", CaptureMembers)!.GetValue(form)!;
        shapes.Add(new EllipseShape { Rect = new Rectangle(603, 701, 97, 90), Fill = true, Color = Color.Red });
        var area = new Rectangle(Point.Empty, input.Image.Size);
        var bounds = AnnotationGeometry.LayerBounds(area, shapes, null);
        Check(bounds.X > 0 && bounds.Y > 0 && bounds.Width < area.Width, "small annotations use a translated tile");
        using (var result = (Bitmap)form.GetType().GetMethod("Composite", CaptureMembers)!.Invoke(form, null)!)
        using (var full = new Bitmap(area.Width, area.Height))
        using (var expected = (Bitmap)input.Image.Clone())
        {
            AnnotationRenderer.RenderLayer(full, area, input.Image, shapes);
            using (var g = Graphics.FromImage(expected)) g.DrawImageUnscaled(full, 0, 0);
            AssertPixels(result, expected, result.Height);
        }
        shapes.Clear();
        shapes.Add(new RectShape { Rect = new Rectangle(60, 60, 180, 120), Fill = true, Color = Color.Red });
        shapes.Add(new MarkerShape { Rectangular = true, Rect = new Rectangle(180, 80, 200, 80), Color = Color.Lime });
        shapes.Add(new EraserShape { Rectangular = true, Rect = new Rectangle(230, 80, 20, 80) });
        tools.Items["rect"]!.PerformClick();
        view.SetZoom(1);
        view.AutoScrollPosition = Point.Empty;
        Application.DoEvents();
        using var frame = new Bitmap(view.ClientSize.Width, view.ClientSize.Height, PixelFormat.Format32bppPArgb);
        var invalid = view.ClientRectangle;
        view.Invalidated += (_, e) => invalid = invalid.IsEmpty ? e.InvalidRect : Rectangle.Union(invalid, e.InvalidRect);
        Point At(int x, int y) => view.ImageBounds.Location + new Size(x, y);
        Color Sample(int x, int y) => frame.GetPixel(At(x, y).X, At(x, y).Y);
        void Mouse(string method, int x, int y) => typeof(Control).GetMethod(method, CaptureMembers)!
            .Invoke(view, [new MouseEventArgs(MouseButtons.Left, 1, At(x, y).X, At(x, y).Y, 0)]);
        void Paint(Rectangle clip)
        {
            using var graphics = Graphics.FromImage(frame);
            graphics.SetClip(clip);
            using var args = new PaintEventArgs(graphics, clip);
            typeof(Control).GetMethod("OnPaint", CaptureMembers)!.Invoke(view, [args]);
            invalid = Rectangle.Empty;
        }
        void CompareDrag(int x, int y)
        {
            Mouse("OnMouseMove", x, y);
            Check(invalid.Width > 0 && invalid.Width < view.ClientSize.Width, "drag repaints a subregion");
            Paint(invalid);
            using var partial = new MemoryStream();
            frame.Save(partial, ImageFormat.Bmp);
            Paint(view.ClientRectangle);
            using var full = new MemoryStream();
            frame.Save(full, ImageFormat.Bmp);
            Check(full.ToArray().AsSpan().SequenceEqual(partial.ToArray()), $"partial drag matches full frame at {x},{y}");
        }

        Paint(invalid);
        var blended = Sample(210, 110).ToArgb();
        Check(blended != Color.Red.ToArgb() && blended != Color.Lime.ToArgb(), "marker is translucent");
        Mouse("OnMouseDown", 95, 100);
        Paint(invalid);
        CompareDrag(205, 100);
        Check(Sample(100, 100).ToArgb() == Color.SteelBlue.ToArgb() && Sample(300, 110).ToArgb() == blended &&
            Sample(240, 110).ToArgb() == Color.SteelBlue.ToArgb(), "moving the bottom shape keeps marker and eraser above it");
        CompareDrag(185, 100);
        Mouse("OnMouseUp", 185, 100);
        Paint(invalid);
        Check(Sample(100, 100).ToArgb() == Color.SteelBlue.ToArgb(), "commit replaces the same shape index");
        tools.Items["undo"]!.PerformClick();
        Paint(invalid);
        Check(Sample(100, 100).ToArgb() == Color.Red.ToArgb(), "undo refreshes cached annotations");
        tools.Items["redo"]!.PerformClick();
        Paint(invalid);
        Check(Sample(100, 100).ToArgb() == Color.SteelBlue.ToArgb(), "redo refreshes cached annotations");
        tools.Items["arrow"]!.PerformClick();
        view.SetZoom(1.25);
        view.AutoScrollPosition = new Point(25, 35);
        Mouse("OnMouseDown", 280, 180);
        Paint(view.ClientRectangle);
        CompareDrag(460, 310);
        CompareDrag(100, 60);
        CompareDrag(275, 215);
        Mouse("OnMouseUp", 275, 215);
        tools.Items["eraser"]!.PerformClick();
        Mouse("OnMouseDown", 220, 110);
        Paint(view.ClientRectangle);
        CompareDrag(380, 170);
        CompareDrag(250, 145);
        Mouse("OnMouseUp", 250, 145);
        tools.Items["ellipse"]!.PerformClick();
        view.SetZoom(.56);
        Mouse("OnMouseDown", 210, 140);
        Paint(view.ClientRectangle);
        CompareDrag(400, 230);
        CompareDrag(170, 80);
        Mouse("OnMouseUp", 170, 80);

        foreach (var tool in new[] { "pen", "marker" })
        {
            tools.Items[tool]!.PerformClick();
            if (tool == "marker") form.GetType().GetMethod("EditCommand", CaptureMembers)!.Invoke(form, ["modebrush"]);
            Mouse("OnMouseDown", 120, 95);
            Paint(view.ClientRectangle);
            CompareDrag(155, 160);
            CompareDrag(260, 180);
            CompareDrag(180, 105);
            for (var i = 1; i <= 16; i++) Mouse("OnMouseMove", 180 - i * 2, 105);
            CompareDrag(145, 107);
            CompareDrag(140, 107);
            CompareDrag(135, 107);
            Mouse("OnMouseUp", 135, 107);
        }

        // Content can change with the same viewport size and destination bounds.
        using var replacement = new Bitmap(input.Image.Width, input.Image.Height);
        using (var g = Graphics.FromImage(replacement)) g.Clear(Color.Gold);
        view.SetImage(replacement);
        Paint(view.ClientRectangle);
        Check(Sample(440, 270).ToArgb() == Color.Gold.ToArgb(), "same-size replacement invalidates scaled background");
        view.ClearImage();
        Paint(view.ClientRectangle);
        Check(frame.GetPixel(100, 100).ToArgb() == AppTheme.Current.Sidebar.ToArgb(), "clearing releases displayed content");
    }

    private static void ViewerPerformance()
    {
        Measure(new Size(3840, 2160), .3, "rect", false);
        Measure(new Size(3840, 2160), 1, "arrow", false);
        Measure(new Size(1600, 10000), .7, "pen", true);
        Measure(new Size(3840, 2160), .3, "rect", true);

        static void Measure(Size size, double zoom, string tool, bool annotated)
        {
            using var input = new PluginImage(new Bitmap(size.Width, size.Height));
            using (var g = Graphics.FromImage(input.Image)) g.Clear(Color.SteelBlue);
            var host = new PluginHostServices(new AppSettings(), (_, _) => { });
            using var form = host.CreatePreview(input, "benchmark.png");
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-20000, -20000);
            form.Show();
            form.ClientSize = new Size(1280, 860);
            var view = Descendants(form).OfType<ZoomImageViewport>().Single();
            var shapes = (List<Shape>)form.GetType().GetField("_shapes", CaptureMembers)!.GetValue(form)!;
            if (annotated)
            {
                shapes.Add(new MosaicShape { Rect = new Rectangle(120, 120, 960, 480) });
                for (var i = 0; i < 40; i++)
                    shapes.Add(new EllipseShape { Rect = new Rectangle(20 + i * 20, i * 10, 200, 160) });
            }
            Descendants(form).OfType<ToolStrip>().Single().Items[tool]!.PerformClick();
            view.SetZoom(zoom);
            view.AutoScrollPosition = Point.Empty;
            Application.DoEvents();
            using var frame = new Bitmap(view.ClientSize.Width, view.ClientSize.Height, PixelFormat.Format32bppPArgb);
            using var graphics = Graphics.FromImage(frame);
            var invalid = view.ClientRectangle;
            view.Invalidated += (_, e) => invalid = invalid.IsEmpty ? e.InvalidRect : Rectangle.Union(invalid, e.InvalidRect);
            var paint = typeof(Control).GetMethod("OnPaint", CaptureMembers)!;
            void Mouse(string method, int x, int y) => typeof(Control).GetMethod(method, CaptureMembers)!
                .Invoke(view, [new MouseEventArgs(MouseButtons.Left, 1, x, y, 0)]);
            Mouse("OnMouseDown", 190, 160);
            var times = new double[40];
            long bytes = 0;
            for (var i = -6; i < times.Length; i++)
            {
                var allocated = GC.GetAllocatedBytesForCurrentThread();
                var start = Stopwatch.GetTimestamp();
                Mouse("OnMouseMove", 450 + i * 12, 310 + i * 5);
                Check(invalid.Width > 0 && invalid.Height > 0, "drag must request a repaint");
                graphics.SetClip(invalid);
                using var args = new PaintEventArgs(graphics, invalid);
                paint.Invoke(view, [args]);
                graphics.Flush();
                invalid = Rectangle.Empty;
                if (i < 0) continue;
                times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                bytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
            }
            Mouse("OnMouseUp", 918, 505);
            Check(shapes.Count == (annotated ? 42 : 1), "benchmark gesture committed");
            Array.Sort(times);
            Console.WriteLine($"{size.Width}x{size.Height} {zoom:P0} {tool}, existing={shapes.Count - 1}: median={times[20]:F2}ms p95={times[37]:F2}ms managed={bytes / times.Length}B/frame");
        }
    }
}
