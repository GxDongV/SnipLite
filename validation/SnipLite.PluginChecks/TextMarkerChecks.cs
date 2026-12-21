using SnipLite;
using SnipLite.Plugin.Abstractions;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void TextMarkerChecks()
    {
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        foreach (var docked in new[] { false, true })
        {
            var bar = new AnnotationBar { Scale = scale, DockedOptions = docked, Tool = ToolKind.Marker };
            var screen = new Size((int)(550 * scale), (int)(720 * scale));
            bar.Layout(new Rectangle(30, 30, 300, 100), screen);
            Check(!bar.ItemBounds("modetext").IsEmpty && bar.ItemSelected("modetext")
                && bar.ItemBounds("width").IsEmpty, "marker opens in text mode");
            using (var theme = AppTheme.Override(docked))
            using (var icon = new Bitmap(80, 80))
            using (var graphics = Graphics.FromImage(icon))
            {
                var tile = new Rectangle(0, 0, 80, 80);
                graphics.Clear(AppTheme.Current.Card);
                FluentIcons.DrawToolbarIcon(graphics, "modetext", tile, scale, AppTheme.Current.Text);
                var ink = VisibleIcon(icon, tile, AppTheme.Current.Card);
                Check(Math.Abs(ink.Height - 16 * scale) <= 1 && Math.Abs(ink.Top + ink.Bottom - 80) <= 2
                    && Math.Abs(ink.Left + ink.Right - 80) <= 2, $"centered text marker glyph at {scale}: {ink}");
            }
            bar.SetAreaMode("modebrush");
            bar.Layout(new Rectangle(30, 30, 300, 100), screen);
            Check(bar.ItemSelected("modebrush") && !bar.ItemBounds("width").IsEmpty, "brush still shows width");
            bar.SetAreaMode("modetext");
            bar.Layout(new Rectangle(30, 30, 300, 100), screen);
            Check(bar.ItemSelected("modetext") && !bar.ItemSelected("modebrush") && !bar.ItemSelected("moderect")
                && bar.ItemBounds("width").IsEmpty && !bar.ItemBounds("opacity").IsEmpty, "text marker options");
            foreach (var tool in new[] { ToolKind.Mosaic, ToolKind.Eraser })
            {
                bar.Tool = tool;
                bar.Layout(new Rectangle(30, 30, 300, 100), screen);
                Check(bar.ItemBounds("modetext").IsEmpty, "other area tools have no text marker");
            }
        }

        var crop = new Rectangle(60, 50, 540, 310);
        var doc = OcrDocument.FromCharacters([
            new("A", new RectangleF(0, 0, 16, 20), ""),
            new("中", new RectangleF(18, 1, 20, 19), ""),
            new("文", new RectangleF(2, 20, 20, 20), Environment.NewLine),
            new("B", new RectangleF(90, 20, 15, 20), "")
        ]);
        var runs = TextMarkerSession.BuildRuns(doc, crop, 3, 0);
        Check(runs.Length == 3 && runs[0].Left == crop.Left && runs[0].Top == crop.Top
            && runs[0].Right >= crop.X + 38, "reverse selection merges adjacent boxes and clips padding");
        var mark = new MarkerShape { TextRuns = runs, Color = Color.Red, Opacity = 40 };
        Check(!StrokeSampler.Supports(mark) && !AnnotationGeometry.Hit(mark, new Point(110, 78), 2)
            && AnnotationGeometry.Hit(mark, new Point(72, 78), 2), "hit runs only, skip column gaps");
        using var layer = new Bitmap(540, 310);
        AnnotationRenderer.RenderLayer(layer, crop, layer, [mark]);
        Check(layer.GetPixel(10, 10).A == 102 && layer.GetPixel(10, 20).A == 102
            && layer.GetPixel(60, 25).A == 0, "overlapping rows receive one transparent fill");
        var copy = (MarkerShape)mark.Clone();
        using (var g = Graphics.FromImage(layer))
        {
            var bounds = AnnotationGeometry.Bounds(mark, g);
            var target = new RectangleF(bounds.X + 8, bounds.Y + 6, bounds.Width * 2, bounds.Height);
            AnnotationGeometry.Transform(copy, mark, bounds, target);
            Check(copy.TextRuns![0].Width == 2 * runs[0].Width && mark.TextRuns![0].Left == crop.Left,
                "transforming a copy preserves history");
        }

        static void Page(Bitmap image, Point origin)
        {
            using var g = Graphics.FromImage(image);
            using var font = new Font("Arial", 36, GraphicsUnit.Pixel);
            g.Clear(Color.White);
            g.TranslateTransform(origin.X, origin.Y);
            g.DrawString("Sample text 123", font, Brushes.Black, 40, 55);
            g.DrawString("Sample text 456", font, Brushes.Black, 40, 150);
        }
        static OcrDocument Document(AnnotationBar bar)
        {
            var deadline = Environment.TickCount64 + 30000;
            var field = typeof(TextMarkerSession).GetField("_document", CaptureMembers)!;
            while (field.GetValue(bar.TextMarker) == null && Environment.TickCount64 < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
            var result = field.GetValue(bar.TextMarker) as OcrDocument;
            Check(result?.Characters.Count > 5, $"local OCR reads sample text: {bar.DisplayStatus}");
            return result!;
        }
        static void Mouse(Control control, string method, Point p) => typeof(Control).GetMethod(method, CaptureMembers)!
            .Invoke(control, [new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0)]);
        var settings = new AppSettings { DetectWindows = false, DetectElements = false, ShowCrosshair = false };
        using (var capture = new CaptureForm(Screen.PrimaryScreen!.Bounds, CaptureMode.Snip, settings, crop))
        {
            var type = typeof(CaptureForm);
            T Field<T>(string name) => (T)type.GetField(name, CaptureMembers)!.GetValue(capture)!;
            void Command(string id) => type.GetMethod("Command", CaptureMembers)!.Invoke(capture, [id]);
            Page(Field<Bitmap>("_screenshot"), crop.Location);
            capture.Show();
            Application.DoEvents();
            var bar = Field<AnnotationBar>("_bar");
            var shapes = Field<List<Shape>>("_shapes");
            Command("marker");
            Check(bar.MarkingText, "F1 starts text recognition on opening the marker");
            var original = Document(bar);
            bar.Color = Color.Magenta;
            bar.MarkerOpacity = 35;
            var start = crop.Location + new Size(68, 78);
            var end = crop.Location + new Size(215, 169);
            Mouse(capture, "OnMouseDown", new Point(490, 170));
            Mouse(capture, "OnMouseUp", new Point(490, 170));
            Check(shapes.Count == 0, "whitespace does not create a freehand stroke");
            Mouse(capture, "OnMouseMove", start);
            Check(capture.Cursor == Cursors.IBeam, "recognized text shows an I-beam");
            Mouse(capture, "OnMouseDown", start);
            Mouse(capture, "OnMouseMove", end);
            Check(shapes.Count == 0 && Field<Shape>("_current") is MarkerShape { TextRuns.Length: 2 },
                "F1 previews two rows without committing");
            Mouse(capture, "OnMouseUp", end);
            Check(shapes is [MarkerShape { TextRuns.Length: 2, Opacity: 35 } m] && m.Color == Color.Magenta,
                "F1 commits a single styled marker");
            using var image = (Bitmap)type.GetMethod("RenderComposite", CaptureMembers)!.Invoke(capture, [crop])!;
            Check(image.GetPixel(105, 78).G < 255 && image.GetPixel(105, 120).G == 255,
                "export contains the marker and preserves the line gap");
            Mouse(capture, "OnMouseDown", start);
            Mouse(capture, "OnMouseUp", start);
            Command("color0");
            Check(shapes[0].Color == AnnotationBar.Palette[0], "reselect and recolor an existing marker");
            Command("undo");
            Check(shapes[0].Color == Color.Magenta, "undo restores color");
            Command("undo");
            Check(shapes.Count == 0, "one undo removes both rows");
            Command("redo");
            Command("modebrush");
            Check(bar.ItemSelected("modebrush"), "F1 allows switching to brush");
            Command("pen");
            Command("marker");
            Check(bar.MarkingText, "returning from another tool defaults to text");
            Check(shapes.Count == 1 && ReferenceEquals(original, Document(bar)), "redo and tool changes reuse recognition");
            Mouse(capture, "OnMouseDown", start);
            Mouse(capture, "OnMouseUp", start);
            type.GetMethod("HandleAnnotationShortcut", CaptureMembers)!.Invoke(capture, [Keys.Delete]);
            Check(shapes.Count == 0, "deleting a multi-row marker removes all of its runs");
        }

        using var input = new PluginImage(new Bitmap(660, 420));
        Page(input.Image, crop.Location);
        var host = new PluginHostServices(settings, (_, _) => { });
        using var viewer = host.CreatePreview(input);
        viewer.StartPosition = FormStartPosition.Manual;
        viewer.Location = new Point(-20000, -20000);
        viewer.Show();
        var view = Descendants(viewer).OfType<ZoomImageViewport>().Single();
        var toolbar = Descendants(viewer).OfType<PreviewToolbar>().Single();
        var tools = Descendants(viewer).OfType<ToolStrip>().Single();
        var viewerType = typeof(PluginImagePreview);
        viewerType.GetMethod("ApplyEdit", CaptureMembers)!.Invoke(viewer, [crop, new List<Shape>(), null, null]);
        tools.Items["marker"]!.PerformClick();
        Check(toolbar.Bar.MarkingText, "viewer starts in text mode");
        var button = toolbar.Bar.ItemBounds("moderect").Location + new Size(5, 5);
        Mouse(toolbar, "OnMouseDown", button);
        Mouse(toolbar, "OnMouseUp", button);
        Check(toolbar.Bar.ItemSelected("moderect"), "viewer allows switching to rectangle");
        tools.Items["marker"]!.PerformClick();
        viewerType.GetMethod("HandleEditKey", CaptureMembers)!.Invoke(viewer, [Keys.H]);
        Check(toolbar.Bar.MarkingText, "viewer reopens in text mode with H");
        Document(toolbar.Bar);
        view.SetZoom(2);
        view.AutoScrollPosition = new Point(50, 20);
        Point At(int x, int y) => view.ImageBounds.Location + new Size(x * 2, y * 2);
        void Drag(int y)
        {
            Mouse(view, "OnMouseDown", At(213, y));
            Mouse(view, "OnMouseMove", At(72, y));
            Mouse(view, "OnMouseUp", At(72, y));
        }
        Drag(78);
        toolbar.Bar.Color = Color.Blue;
        Drag(169);
        var marks = (List<Shape>)viewerType.GetField("_shapes", CaptureMembers)!.GetValue(viewer)!;
        Check(marks is [MarkerShape, MarkerShape second] && second.Color == Color.Blue
            && marks[0].Color != Color.Blue, "viewer applies independent colors on consecutive reverse drags");
        using var result = (Bitmap)viewerType.GetMethod("Composite", CaptureMembers)!.Invoke(viewer, null)!;
        Check(result.Size == crop.Size && result.GetPixel(110, 169).R < 255 && result.GetPixel(110, 120).R == 255,
            "zoomed and scrolled crop exports at original coordinates");
        tools.Items["undo"]!.PerformClick();
        Check(marks.Count == 1, "viewer undoes one gesture at a time");
        Mouse(view, "OnMouseDown", At(110, 169));
        Mouse(view, "OnMouseMove", At(220, 169));
        viewerType.GetMethod("HandleEditKey", CaptureMembers)!.Invoke(viewer, [Keys.Escape]);
        Mouse(view, "OnMouseUp", At(220, 169));
        Check(marks.Count == 1, "Escape cancels the draft without changing history");
        tools.Items["redo"]!.PerformClick();
        Check(marks.Count == 2, "redo survives a canceled gesture");

        var session = new TextMarkerSession();
        var callbacks = 0;
        var first = session.EnsureAsync(crop, OcrModelKind.Tiny, () => new Bitmap(540, 310), () => callbacks++);
        session.Clear();
        var blank = session.EnsureAsync(new Rectangle(0, 0, 100, 100), OcrModelKind.Tiny,
            () => new Bitmap(100, 100), () => callbacks++);
        var deadline = Environment.TickCount64 + 30000;
        while ((!first.IsCompleted || !blank.IsCompleted) && Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }
        Check(first.IsCompletedSuccessfully && blank.IsCompletedSuccessfully && callbacks == 1
            && session.Status.Length > 0 && session.Begin(new Point(4, 4), 4, toolbar.Bar) is null,
            "a canceled request cannot overwrite empty-image feedback or create a marker");
    }
}
