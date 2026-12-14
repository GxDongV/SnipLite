using SnipLite;
using SnipLite.Localization;
using SnipLite.Plugin.Abstractions;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void PopupUi()
    {
        LanguageService.Configure("zh-CN");
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        var settings = new AppSettings { DetectElements = false, DetectWindows = false, ShowCrosshair = false };
        CheckSizeRendering();
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            var bar = new AnnotationBar { Tool = ToolKind.Step, Scale = scale, DockedOptions = true, DockedCommandHeight = 48 };
            bar.Layout(Rectangle.Empty, new Size(370, 600));
            var anchor = bar.PopupAnchor("stepstyle");
            Check(anchor.Bounds.Left == 0 && anchor.Bounds.Top == -48 && anchor.Bounds.Bottom == bar.Bounds.Bottom,
                $"anchor includes wrapped rows at {scale}");
            var area = new Rectangle(-1280, 50, 1280, 960);
            var size = new Size(370, 235);
            foreach (var above in new[] { true, false })
            {
                var field = new Rectangle(-60, above ? 870 : 90, 50, 120);
                var placement = FluentChooser.Place(field, area, size.Height, bar.RowGap);
                var bounds = new Rectangle(placement.Location(size), size);
                Check(area.Contains(bounds) && (above ? field.Top - bounds.Bottom : bounds.Top - field.Bottom) == bar.RowGap,
                    $"screen edge placement at {scale}");
            }
            using var arrow = new Bitmap((int)(84 * scale), (int)Math.Round(34 * scale));
            using var g = Graphics.FromImage(arrow);
            g.Clear(Color.White);
            using var theme = AppTheme.Override(false);
            FluentChooser.DrawField(g, new Rectangle(Point.Empty, arrow.Size), scale, Color.White, Color.White);
            var rows = Enumerable.Range(0, arrow.Height).Where(y => Enumerable.Range(0, arrow.Width)
                .Any(x => arrow.GetPixel(x, y).R < 218)).ToArray();
            Check(rows.Length > 2 && Math.Abs(rows.First() + rows.Last() + 1 - arrow.Height) <= 1, $"centered arrow at {scale}");
        }

        using (AppTheme.Override(false))
        using (var form = new CaptureForm(work, CaptureMode.Snip, settings, work))
        {
            var source = (Bitmap)typeof(CaptureForm).GetField("_screenshot", CaptureMembers)!.GetValue(form)!;
            using (var g = Graphics.FromImage(source)) g.Clear(Color.FromArgb(139, 146, 157));
            form.Show();
            Application.DoEvents();
            var bar = (AnnotationBar)typeof(CaptureForm).GetField("_bar", CaptureMembers)!.GetValue(form)!;
            bar.ManualLocation = new Point(Math.Max(12, work.Width / 2 - (int)(350 * bar.Scale)),
                Math.Max(12, work.Height / 2 - (int)(270 * bar.Scale)));
            ExercisePopups(form, bar, "capture", id => typeof(CaptureForm).GetMethod("Command", CaptureMembers)!.Invoke(form, [id]));
        }
        using (AppTheme.Override(true))
        using (var input = new PluginImage(new Bitmap(800, 540)))
        using (var viewer = new PluginImagePreview(input, settings, (_, _) => { }, new FakeHost()))
        {
            using (var g = Graphics.FromImage(input.Image)) g.Clear(Color.FromArgb(95, 104, 117));
            viewer.Show();
            Application.DoEvents();
            var toolbar = viewer.Controls.OfType<PreviewToolbar>().Single();
            ExercisePopups(toolbar, toolbar.Bar, "viewer", id =>
                typeof(PluginImagePreview).GetMethod("EditCommand", CaptureMembers)!.Invoke(viewer, [id]));
        }
    }

    private static void ExercisePopups(Control owner, AnnotationBar bar, string name, Action<string> command)
    {
        static void Settle()
        {
            var until = Environment.TickCount64 + 190;
            do { Application.DoEvents(); Thread.Sleep(8); } while (Environment.TickCount64 < until);
        }
        foreach (var (tool, options) in new (string, string[])[] {
            ("step", ["stepstyle", "stepsequence", "stepsize"]), ("rect", ["width"]),
            ("arrow", ["arrowstyle"]), ("text", ["fontfamily", "fontsize"]) })
        {
            command(tool);
            Settle();
            foreach (var id in options)
            {
                command(id);
                Application.DoEvents();
                var focus = Control.FromHandle(GetFocus());
                Check(focus?.Parent is ContextMenuStrip, $"{name} {id} opens and receives focus ({focus})");
                var menu = (ContextMenuStrip)focus!.Parent!;
                var initial = menu.Bounds;
                Settle();
                var rows = owner.RectangleToScreen(bar.Bounds);
                Check(menu.Visible && initial == menu.Bounds, $"{name} {id} stays in place during fade");
                Check(menu.Top == rows.Bottom + bar.RowGap || menu.Bottom == rows.Top - bar.DockedCommandHeight - bar.RowGap,
                    $"{name} {id} avoids entire toolbar {menu.Bounds} vs {rows}");
                Check(menu.Items.OfType<ToolStripControlHost>().All(h => menu.ClientRectangle.Contains(h.Control.Bounds)),
                    $"{name} {id} content fits");
                Check(menu.Padding == new Padding(bar.RowGap) && menu.Items[0].Bounds.Top == bar.RowGap &&
                    menu.Height - menu.Items[menu.Items.Count - 1].Bounds.Bottom == bar.RowGap,
                    $"{name} {id} symmetric inset after WinForms layout");
                if (id is "stepstyle" or "width")
                    Check(menu.Left == owner.PointToScreen(bar.OptionsBounds.Location).X, $"{name} {id} aligns with left edge");
                else Check(menu.Left == owner.PointToScreen(bar.ItemBounds(id).Location).X, $"{name} {id} aligned to field");
                rows.Y -= bar.DockedCommandHeight;
                rows.Height += bar.DockedCommandHeight;
                var region = Rectangle.Union(rows, menu.Bounds);
                region.Width = Math.Min(region.Width, Math.Max(menu.Right - region.Left + 16, (int)(548 * bar.Scale)));
                region.Inflate(12, 12);
                region.Intersect(owner.FindForm()!.RectangleToScreen(owner.FindForm()!.ClientRectangle));
                using var bitmap = new Bitmap(region.Width, region.Height);
                using (var g = Graphics.FromImage(bitmap)) g.CopyFromScreen(region.Location, Point.Empty, region.Size);
                bitmap.Save(Path.Combine(AppContext.BaseDirectory, $"popup-{name}-{id}.png"));
                if (focus is AnnotationSizeSlider slider)
                {
                    var form = owner.FindForm()!;
                    var capture = form as CaptureForm;
                    var view = form.Controls.OfType<ZoomImageViewport>().FirstOrDefault();
                    var canvas = (Control?)view ?? form;
                    var shapes = (List<Shape>)form.GetType().GetField("_shapes", CaptureMembers)!.GetValue(form)!;
                    var count = shapes.Count;
                    var next = bar.Steps.Next;
                    int Px(int units) => (int)Math.Round(units * bar.Scale);
                    void Slide(string method, int value)
                    {
                        var x = Px(18) + (int)Math.Round((slider.Width - Px(88)) * (value - bar.MinimumWidth)
                            / (double)(AnnotationBar.MaxStrokeWidth - bar.MinimumWidth));
                        typeof(AnnotationSizeSlider).GetMethod(method, CaptureMembers)!.Invoke(slider,
                            [new MouseEventArgs(MouseButtons.Left, 1, x, Px(21), 0)]);
                        Application.DoEvents();
                    }
                    var original = (int)bar.ActiveWidth;
                    Slide("OnMouseDown", original);
                    Check(bar.SizePreview.Popup == menu.Bounds, "press without value change also shows preview");
                    Slide("OnMouseMove", 57);
                    Settle();
                    Check(bar.ActiveWidth == 57 && bar.SizePreview.Popup.HasValue, "drag updates feedback");
                    var area = view == null ? (Rectangle)typeof(CaptureForm).GetField("_selection", CaptureMembers)!.GetValue(capture)!
                        : Rectangle.Intersect(view.ImageBounds, view.ClientRectangle);
                    var center = canvas.PointToScreen(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2));
                    var shot = Rectangle.Union(region, new Rectangle(center.X - 95, center.Y - 95, 190, 190));
                    shot.Intersect(form.RectangleToScreen(form.ClientRectangle));
                    using var live = new Bitmap(shot.Width, shot.Height);
                    using (var g = Graphics.FromImage(live)) g.CopyFromScreen(shot.Location, Point.Empty, shot.Size);
                    live.Save(Path.Combine(AppContext.BaseDirectory, $"size-{name}-{id}.png"));
                    if (view != null)
                    {
                        using var export = (Bitmap)typeof(PluginImagePreview).GetMethod("Composite", CaptureMembers)!.Invoke(form, null)!;
                        Check(export.GetPixel(400, 270).ToArgb() == Color.FromArgb(95, 104, 117).ToArgb(), "export excludes sample");
                    }
                    Slide("OnMouseUp", 57);
                    Check(bar.SizePreview.Popup == null && shapes.Count == count && bar.Steps.Next == next, "release clears without committing");
                    Slide("OnMouseDown", 57);
                }
                menu.Close();
                Application.DoEvents();
                Check(bar.SizePreview.Popup == null, "closing clears preview");
            }
        }
    }

    private static void CheckSizeRendering()
    {
        using var canvas = new Panel { Size = new Size(240, 240) };
        var bar = new AnnotationBar { Tool = ToolKind.Step, ActiveWidth = 57, Color = Color.DodgerBlue, DockedOptions = true };
        bar.Steps.Next = 14;
        bar.SizePreview.Popup = canvas.RectangleToScreen(new Rectangle(0, -90, 200, 70));
        using var actual = new Bitmap(240, 240);
        using var expected = new Bitmap(240, 240);
        using var g = Graphics.FromImage(actual);
        using var reference = Graphics.FromImage(expected);
        reference.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        foreach (var sequence in Enum.GetValues<StepSequence>())
        foreach (var style in Enum.GetValues<StepStyle>())
        foreach (var fill in new[] { true, false })
        {
            bar.StepStyle = style;
            bar.StepSequence = sequence;
            bar.Fill = fill;
            g.Clear(Color.White);
            reference.Clear(Color.White);
            bar.SizePreview.Draw(g, canvas, bar, canvas.ClientRectangle, scale);
            bar.StartShape(new Point(120, 120), scale).Render(reference, expected);
            using var a = new MemoryStream();
            using var b = new MemoryStream();
            actual.Save(a, System.Drawing.Imaging.ImageFormat.Bmp);
            expected.Save(b, System.Drawing.Imaging.ImageFormat.Bmp);
            Check(a.ToArray().AsSpan().SequenceEqual(b.ToArray()), $"preview matches {style} {sequence} {fill} {scale}");
        }
        Check(bar.Steps.Next == 14, "rendering never consumes a number");
        foreach (var tool in new[] { ToolKind.Pen, ToolKind.Rectangle, ToolKind.Ellipse, ToolKind.Arrow, ToolKind.Marker,
            ToolKind.Mosaic, ToolKind.Eraser })
        foreach (var zoom in new[] { .5f, 1f, 2f })
        {
            bar.Tool = tool;
            bar.ActiveWidth = 64;
            g.Clear(Color.White);
            bar.SizePreview.Draw(g, canvas, bar, canvas.ClientRectangle, 1, zoom, zoom);
            var radius = (int)(32 * zoom);
            Check(actual.GetPixel(120 + radius - 2, 120).ToArgb() != Color.White.ToArgb()
                && actual.GetPixel(120 + radius + 1, 120).ToArgb() == Color.White.ToArgb()
                && actual.GetPixel(120, 120 + radius + 8).ToArgb() == Color.White.ToArgb(), $"clean {tool} footprint at {zoom}");
        }
    }
}
