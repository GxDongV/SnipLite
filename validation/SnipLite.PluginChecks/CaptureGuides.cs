using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void CaptureToolbarExpansion()
    {
        var work = new Rectangle(-1920, 50, 1920, 1080);
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        foreach (var above in new[] { true, false })
        {
            var selection = new Rectangle(-1220, above ? work.Bottom - 190 : work.Top + 10, 500, 180);
            var bar = new AnnotationBar { Scale = scale, AllowDrag = true };
            void Layout() => bar.Layout(selection, work.Size, work.Location);
            Layout();
            var main = bar.MainBounds;
            void Preview(string name)
            {
                if (scale != 1 || !above) return;
                using var image = new Bitmap(main.Width + 40, 172);
                using var g = Graphics.FromImage(image);
                g.Clear(Color.FromArgb(144, 149, 157));
                g.TranslateTransform(20 - main.Left, 132 - selection.Top);
                g.FillRectangle(Brushes.WhiteSmoke, selection);
                g.DrawRectangle(Pens.DodgerBlue, selection);
                bar.Render(g);
                image.Save(Path.Combine(AppContext.BaseDirectory, $"toolbar-bottom-{name}.png"));
            }
            Preview("collapsed");
            var gap = (int)Math.Round(10 * scale);
            Check(bar.Bounds == main && (above ? selection.Top - main.Bottom : main.Top - selection.Bottom) == gap,
                $"collapsed bar sits one gap from the selection at {scale}, above={above}");
            bar.Tool = ToolKind.Text;
            Layout();
            Check(main == bar.MainBounds && (above ? main.Top - bar.OptionsBounds.Bottom
                : bar.OptionsBounds.Top - main.Bottom) == bar.RowGap, "options expand away from the selection");
            Preview("expanded");
            var anchor = bar.PopupAnchor("fontsize");
            var popup = FluentChooser.Place(anchor.Bounds, work, 100, bar.RowGap, anchor.PreferAbove);
            Check(popup.Above == above, "option popups follow the row expansion direction when space permits");
            bar.Status = "Result";
            bar.ResultCopyVisible = true;
            bar.AttachedPanelHeight = 60;
            Layout();
            Check(main == bar.MainBounds && (above ? bar.OptionsBounds.Top - bar.MessageBounds.Bottom
                : bar.MessageBounds.Top - bar.OptionsBounds.Bottom) == bar.RowGap, "message follows the options");
            Check((above ? bar.Bounds.Top - bar.AttachedPanelTop - 60 : bar.AttachedPanelTop - bar.Bounds.Bottom) == bar.RowGap
                && work.Contains(bar.Bounds) && bar.AttachedPanelTop >= work.Top && bar.AttachedPanelTop + 60 <= work.Bottom,
                "attached controls stay outside the rows in the work area");
            foreach (var (rect, id) in bar.Items)
                Check((main.Contains(rect) || bar.OptionsBounds.Contains(rect) || bar.MessageBounds.Contains(rect))
                    && bar.HitTest(new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2)) == id,
                    $"expanded toolbar hit target matches {id}");
            bar.Tool = ToolKind.None;
            bar.Status = "";
            bar.AttachedPanelHeight = 0;
            Layout();
            Check(bar.Bounds == main, "closing options restores the original row without blank space");
        }
    }

    private static void CaptureCrosshairFlow()
    {
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using var capture = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            DetectWindows = false, DetectElements = false, CopyAfterCapture = false,
            AutoMagnifier = false, ShowCrosshair = true
        });
        capture.Show();
        Application.DoEvents();
        var type = typeof(CaptureForm);
        var guides = (CaptureCrosshair)type.GetField("_crosshair", CaptureMembers)!.GetValue(capture)!;
        void Mouse(string method, int x, int y) =>
            type.GetMethod(method, CaptureMembers)!.Invoke(capture, [new MouseEventArgs(MouseButtons.Left, 1, x, y, 0)]);
        bool Showing() => capture.OwnedForms.Count(form => form.Visible) == 2;
        Mouse("OnMouseDown", 110, 110);
        Mouse("OnMouseMove", 450, 360);
        Check(Showing() && guides.HorizontalBounds.Top == screen.Top + 360 && guides.VerticalBounds.Left == screen.Left + 450,
            "screen guides track a manual selection even when automatic magnification is disabled");
        Mouse("OnMouseUp", 450, 360);
        Check(!Showing(), "screen guides hide after selection");
        Mouse("OnMouseDown", 450, 360);
        Mouse("OnMouseMove", 480, 390);
        Check(Showing() && guides.HorizontalBounds.Top == screen.Top + 390 && guides.VerticalBounds.Left == screen.Left + 480,
            "screen guides track handle resizing");
        Mouse("OnMouseUp", 480, 390);
        Check(!Showing(), "screen guides hide after resizing");
        type.GetMethod("OnKeyDown", CaptureMembers)!.Invoke(capture, [new KeyEventArgs(Keys.Menu)]);
        Check(Showing(), "Alt shows screen guides while inspecting a selection");
        type.GetMethod("OnKeyUp", CaptureMembers)!.Invoke(capture, [new KeyEventArgs(Keys.Menu)]);
        Check(!Showing(), "releasing Alt hides screen guides");
    }

    private static void MagnifierGuides()
    {
        var settings = new AppSettings
        {
            DetectWindows = false, DetectElements = false, ShowCrosshair = false, MaskOpacity = 128,
            MagnifierMask = false, MagnifierBorder = false, MagnifierAnchors = false
        };
        Check(settings.MagnifierZoom == 10 && settings.ShowMagnifierReticle, "default single-cell cross at 10x");
        var screen = new Rectangle(Screen.FromPoint(Cursor.Position).Bounds.Location, new Size(800, 600));
        using var capture = new CaptureForm(screen, CaptureMode.Snip, settings);
        var type = typeof(CaptureForm);
        var source = (Bitmap)type.GetField("_screenshot", CaptureMembers)!.GetValue(capture)!;
        var sample = Color.FromArgb(99, 110, 123);
        using (var background = Graphics.FromImage(source)) background.Clear(sample);
        using var image = new Bitmap(screen.Width, screen.Height);
        using var graphics = Graphics.FromImage(image);
        var point = new Point(200, 200);
        var frame = (CaptureForm.MagnifierFrame)type.GetMethod("MagnifierLayout", CaptureMembers)!.Invoke(capture, [point])!;
        var cell = frame.Cell;
        var draw = type.GetMethod("DrawMagnifier", CaptureMembers)!;
        void Draw() => draw.Invoke(capture, [graphics, frame]);
        int Pixel(int x, int y) => image.GetPixel(cell.X + x, cell.Y + y).ToArgb();
        int original = sample.ToArgb();
        Draw();
        var tint = Pixel(-1, 0);
        Check(tint != original && cell.Width == 10, "guide is visible at the configured scale");
        for (int y = -10; y < 20; y++)
        for (int x = -10; x < 20; x++)
        {
            var arm = (x >= 0 && x < 10) ^ (y >= 0 && y < 10);
            Check(Pixel(x, y) == (arm ? tint : original), "arms are one cell wide, with no center tint or overdraw");
        }
        settings.ShowMagnifierReticle = false;
        var selection = new Rectangle(point, new Size(120, 90));
        type.GetField("_hoverOutlineFrame", CaptureMembers)!.SetValue(capture, (RectangleF)selection);
        Draw();
        Check(Pixel(-1, 0) == original && Pixel(-15, -15) == original, "guides can be disabled independently");
        settings.MagnifierMask = true;
        Draw();
        Check(Pixel(-15, -15) != original && Pixel(15, 15) == original, "smart selection mask darkens only the outside");
        settings.MagnifierMask = false;
        settings.MagnifierBorder = true;
        Draw();
        Check((Pixel(0, 15) != original || Pixel(-1, 15) != original) && Pixel(-15, -15) == original,
            "smart selection outline can be shown without a mask");
        settings.MagnifierBorder = false;
        settings.MagnifierAnchors = true;
        Draw();
        Check(Pixel(-5, -5) == Color.White.ToArgb(), "smart selection handles can be shown without a border");
        settings.ShowMagnifierReticle = settings.MagnifierMask = settings.MagnifierBorder = true;
        Draw();
        for (int y = 0; y < cell.Height; y++)
        for (int x = 0; x < cell.Width; x++)
            Check(Pixel(x, y) == original, "overlapping guides preserve every pixel of the sample");
        using var preview = image.Clone(frame.Lens, image.PixelFormat);
        preview.Save(Path.Combine(AppContext.BaseDirectory, "magnifier-guides.png"));

        // Missing Chinese glyphs can render as identical boxes even when the resource text is correct.
        Bitmap Readout(string info)
        {
            graphics.Clear(sample);
            draw.Invoke(capture, [graphics, frame with { Info = info }]);
            return image.Clone(frame.Label, image.PixelFormat);
        }
        using var first = Readout("屏");
        using var second = Readout("幕");
        Check(Enumerable.Range(0, first.Height).Any(y => Enumerable.Range(0, first.Width)
            .Any(x => first.GetPixel(x, y) != second.GetPixel(x, y))),
            "the magnifier draws distinct Chinese characters for the screen coordinates");
    }
}
