using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    // Check the actual desktop before mouse-up, which otherwise forces a full repaint.
    private static void ToolbarDragPixels()
    {
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        var background = Color.FromArgb(49, 82, 101);
        using var form = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            DetectWindows = false, DetectElements = false, CopyAfterCapture = false,
            ShowCrosshair = false, AutoMagnifier = false, MaskOpacity = 0
        }, screen);
        var type = typeof(CaptureForm);
        var bar = (AnnotationBar)type.GetField("_bar", CaptureMembers)!.GetValue(form)!;
        var frozen = (Bitmap)type.GetField("_screenshot", CaptureMembers)!.GetValue(form)!;
        using (var g = Graphics.FromImage(frozen)) g.Clear(background);
        bar.Tool = ToolKind.Pen;
        bar.ManualLocation = new Point(40, 64);
        form.Show();
        type.GetMethod("EnsureTranslationPanel", CaptureMembers)!.Invoke(form, null);
        var panel = form.Controls.OfType<TranslationPanel>().Single();
        panel.BeginTranslation(false);
        panel.Show();
        panel.SetError("未识别到文字，请调整选区。");
        form.Refresh();
        void Pump(int duration)
        {
            var until = Environment.TickCount64 + duration;
            do { Application.DoEvents(); Thread.Sleep(4); } while (Environment.TickCount64 < until);
        }
        void Mouse(string method, Point point)
        {
            type.GetMethod(method, CaptureMembers)!.Invoke(form, [new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0)]);
            form.Update();
        }
        Pump(360);
        var grip = new Point(bar.DragHandle.Left + bar.DragHandle.Width / 2, bar.DragHandle.Top + bar.DragHandle.Height / 2);
        var region = Rectangle.Union(bar.Bounds, panel.Bounds);
        Check(panel.Visible && bar.OptionsBounds.Height > 0 && bar.DragHandle.Contains(grip), "three visible rows before dragging");
        Mouse("OnMouseDown", grip);
        var end = grip;
        void Move(Point target)
        {
            end = target;
            Mouse("OnMouseMove", end);
            region = Rectangle.Union(region, Rectangle.Union(bar.Bounds, panel.Bounds));
        }
        void CheckPixels(string stage)
        {
            Thread.Sleep(60); // Wait for composition without dispatching unrelated hardware mouse moves.
            Check(bar.DragHandle.Contains(end) && form.Capture, $"drag is still active during {stage}");
            using var image = new Bitmap(region.Width, region.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(image))
                g.CopyFromScreen(form.PointToScreen(region.Location), Point.Empty, image.Size);
            image.Save(Path.Combine(AppContext.BaseDirectory, $"toolbar-drag-{stage}.png"));
            // The centered one-pixel border extends half a pixel beyond the layout rect.
            var main = Rectangle.Inflate(bar.MainBounds, 1, 1);
            var options = Rectangle.Inflate(bar.OptionsBounds, 1, 1);
            var stale = 0;
            for (var y = 0; y < image.Height; y += 2)
            for (var x = 0; x < image.Width; x += 2)
            {
                var p = new Point(region.X + x, region.Y + y);
                if (main.Contains(p) || options.Contains(p) || panel.Bounds.Contains(p)) continue;
                if (image.GetPixel(x, y).ToArgb() != background.ToArgb()) stale++;
            }
            Check(stale == 0, $"{stage} restores all exposed rows and gaps ({stale} unexpected samples)");
            region = Rectangle.Union(bar.Bounds, panel.Bounds);
        }
        var step = Math.Max(8, bar.MainBounds.Height / 3);
        for (var i = 1; i <= 12; ++i) Move(grip + new Size(i * 2, i * step));
        CheckPixels("down");
        for (var i = 11; i >= 0; --i) Move(grip + new Size(i * 2, i * step));
        CheckPixels("up");
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        Move(new Point(grip.X, work.Bottom - screen.Top - bar.MainBounds.Height));
        Check(panel.Bottom < bar.OptionsBounds.Top, "translation row flips above the options");
        CheckPixels("flip");
        Move(grip);
        CheckPixels("return");
        Mouse("OnMouseUp", end);
    }

    private static void ToolbarDragging()
    {
        var work = new Rectangle(-1920, 80, 1920, 1000);
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            var tools = new AnnotationBar { AllowDrag = true, Scale = scale, Tool = ToolKind.Rectangle };
            var tall = Rectangle.Inflate(work, -420, -30);
            tools.Layout(tall, work.Size, work.Location);
            Check(!tools.DragHandle.IsEmpty && tools.MainBounds.Contains(tools.DragHandle)
                && !tools.Items.Any(i => i.Rect.IntersectsWith(tools.DragHandle)), $"large selection exposes a separate handle at {scale}");
            if (scale == 1.25f)
            {
                using var bitmap = new Bitmap(tools.Bounds.Width + 20, tools.Bounds.Height + 20);
                using var g = Graphics.FromImage(bitmap);
                g.Clear(AppTheme.Current.Window);
                g.TranslateTransform(10 - tools.Bounds.Left, 10 - tools.Bounds.Top);
                tools.Render(g);
                bitmap.Save(Path.Combine(AppContext.BaseDirectory, "toolbar-drag.png"));
            }
            tools.AttachedPanelHeight = 60;
            foreach (var corner in new[] { new Point(-3000, -30), new Point(300, 1400) })
            {
                tools.ManualLocation = corner;
                tools.Layout(work, work.Size, work.Location);
                Check(work.Contains(tools.Bounds) && tools.AttachedPanelTop + 60 <= work.Bottom,
                    $"toolbar and attached panel stay in work area at {scale}");
            }
            tools.Layout(new Rectangle(-1500, 130, 240, 100), work.Size, work.Location);
            Check(tools.DragHandle.IsEmpty && tools.ManualLocation is null, "small selections return to automatic placement");
        }

        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using var capture = new CaptureForm(screen, CaptureMode.Snip,
            new AppSettings { DetectWindows = false, DetectElements = false, ShowCrosshair = false }, screen);
        capture.Show();
        Application.DoEvents();
        var type = typeof(CaptureForm);
        var bar = (AnnotationBar)type.GetField("_bar", CaptureMembers)!.GetValue(capture)!;
        var shapes = (List<Shape>)type.GetField("_shapes", CaptureMembers)!.GetValue(capture)!;
        var selection = type.GetField("_selection", CaptureMembers)!;
        var original = (Rectangle)selection.GetValue(capture)!;
        static Point Center(Rectangle r) => new(r.Left + r.Width / 2, r.Top + r.Height / 2);
        void Mouse(string name, Point p)
        {
            type.GetMethod(name, CaptureMembers)!.Invoke(capture, [new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0)]);
            capture.Update();
        }
        void Click(string id)
        {
            var p = Center(bar.ItemBounds(id));
            Mouse("OnMouseDown", p);
            Mouse("OnMouseUp", p);
        }
        Check(!bar.DragHandle.IsEmpty, "full screen shows toolbar handle");
        Click("rect");
        var old = bar.MainBounds;
        var grip = Center(bar.DragHandle);
        var target = new Point(grip.X, 90);
        Mouse("OnMouseDown", grip);
        Mouse("OnMouseMove", grip + new Size(1, 1));
        Check(bar.ManualLocation is null, "tiny movement does not drag toolbar");
        Mouse("OnMouseMove", target);
        Mouse("OnMouseUp", target);
        Check(!capture.Capture && bar.DragHandle.Contains(target) && bar.OptionsBounds.Top == bar.MainBounds.Bottom + bar.RowGap
            && !bar.Bounds.IntersectsWith(old), "dragging relocates both rows");
        Check(shapes.Count == 0 && original.Equals(selection.GetValue(capture)), "toolbar drag does not edit screenshot");
        var placed = bar.MainBounds;
        Mouse("OnMouseDown", target);
        Mouse("OnMouseMove", grip);
        type.GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(capture, [new Message(), Keys.Escape]);
        capture.Update();
        Check(!capture.Capture && bar.MainBounds == placed && capture.Visible, "Escape cancels only the toolbar drag");
        var start = Center(old);
        Mouse("OnMouseDown", start);
        Mouse("OnMouseMove", start + new Size(60, 24));
        Mouse("OnMouseUp", start + new Size(60, 24));
        Check(shapes is [RectShape] && original.Equals(selection.GetValue(capture)), "previously covered area accepts a rectangle");
        Click("undo");
        Check(shapes.Count == 0 && bar.MainBounds == placed, "relocated undo button still works");

        type.GetMethod("EnsureTranslationPanel", CaptureMembers)!.Invoke(capture, null);
        var translation = capture.Controls.OfType<TranslationPanel>().Single();
        translation.BeginTranslation(true);
        translation.Show();
        translation.SetResult(new TranslationResult("对照面板", "en"));
        capture.Refresh();
        var card = capture.Controls.OfType<TranslationComparison>().Single();
        var button = Center(bar.ItemBounds("rect"));
        card.Bounds = new Rectangle(button.X - 35, button.Y - 45, 480, translation.Bottom - button.Y + 160);
        capture.Update();
        Check(card.Bounds.Contains(button) && !card.Region!.IsVisible(button.X - card.Left, button.Y - card.Top),
            "F1 toolbar receives clicks through overlapping translation card");
        Check(capture.Controls.GetChildIndex(translation) < capture.Controls.GetChildIndex(card)
            && card.Bounds.IntersectsWith(translation.Bounds), "translation actions remain above the overlapping card");
        Click("rect");
        Check(bar.Tool == ToolKind.None, "F1 toolbar command still works above comparison");
    }

    // Opt in only on an interactive desktop. Sample the synthetic background of this test form.
    private static void VerifyExposedPixels(Form host, TranslationComparison card, Action<string, Point> pointer, Action<int> pump)
    {
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        host.BackColor = Color.FromArgb(47, 75, 93);
        host.TopMost = true;
        host.Location = work.Location;
        host.Activate();
        host.BringToFront();
        host.ClientSize = new Size(Math.Min(1000, work.Width - 30), Math.Min(740, work.Height - 60));
        card.Arrange(host.ClientRectangle, new Rectangle(20, 100, 260, 230), Rectangle.Empty);
        card.Bounds = new Rectangle(320, 135, 420, 390);
        card.BringToFront();
        pump(180);
        var header = new Point(18, 25);
        var start = card.Bounds;
        Color Sample(int x, int y)
        {
            using var bmp = new Bitmap(1, 1, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(host.PointToScreen(new Point(x,y)), Point.Empty, bmp.Size);
            return bmp.GetPixel(0,0);
        }
        var deadline = Environment.TickCount64 + 3000;
        while (Sample(52,320) != host.BackColor && Environment.TickCount64 < deadline) pump(40);
        Check(Sample(52,320) == host.BackColor && Sample(340,155) != host.BackColor, "test card and its background are visible");
        pointer("OnMouseDown", header);
        for (var i = 0; i < 16; ++i)
        {
            pointer("OnMouseMove", header - new Size(9, 4));
            host.Update();
        }
        Check(card.Left == start.Left - 144 && card.Top == start.Top - 64, "all 16 drag positions reached");
        void CheckStrip()
        {
            var area = Rectangle.FromLTRB(card.Right + 3, start.Top + 3, start.Right, start.Bottom - 3);
            using var image = new Bitmap(area.Width, area.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var graphics = Graphics.FromImage(image))
                graphics.CopyFromScreen(host.PointToScreen(area.Location), Point.Empty, area.Size);
            var errors = 0;
            for (var y = 0; y < area.Height; y++)
            for (var x = 0; x < area.Width; x++)
                if (image.GetPixel(x, y).ToArgb() != host.BackColor.ToArgb()) errors++;
            Check(errors == 0, $"exposed area contains {errors} unexpected pixels out of {area.Width * area.Height}, sample {image.GetPixel(0,0)}, expected {host.BackColor}");
            Console.WriteLine($"Drag trail: {errors} unexpected pixels out of {area.Width * area.Height}.");
        }
        pump(150);
        CheckStrip();
        pointer("OnMouseUp", header);
        pump(150);
        CheckStrip();
        var strip = new Rectangle(card.Left - 40, card.Top + 160, card.Width + 90, 48);
        var marker = Color.FromArgb(32, 129, 163);
        host.Paint += (_, e) =>
        {
            using var fill = new SolidBrush(marker);
            e.Graphics.FillRectangle(fill, strip);
        };
        card.Arrange(host.ClientRectangle, Rectangle.Empty, strip, new(strip, Rectangle.Empty, Rectangle.Empty));
        host.Invalidate();
        pump(150);
        Check(Sample(card.Left + 50, strip.Top + 20) == marker, "painted toolbar visible above reader");
        Check(Sample(card.Left + 50, strip.Bottom + 12) != marker, "reader outside toolbar still visible");
        host.Location = new Point(-20000, -20000);
        host.TopMost = false;
    }

    private static void IssueFlow()
    {
        PluginRegionChecks();
        ToolbarDragging();
        LargeTranslationChecks();
        DeepSeekChecks();
        var settings = new AppSettings();
        Check(settings.PinAutoOcr && settings.PinDirectTextSelection && settings.CanSelectPinText(Keys.None), "direct pin selection by default");
        settings.PinDirectTextSelection = false;
        Check(!settings.CanSelectPinText(Keys.None) && settings.CanSelectPinText(Keys.Control), "Ctrl selection instead of unmodified drag");
        settings.PinTextModifier = Keys.Shift;
        Check(!settings.CanSelectPinText(Keys.Control) && settings.CanSelectPinText(Keys.Shift), "remapped text selection");
        var copied = 0;
        bool Copy() { copied++; return true; }
        Check(!CaptureForm.CompleteOcr(settings.CaptureOcrCompletion, "text", Copy) && copied == 0, "OCR preview by default");
        Check(!CaptureForm.CompleteOcr(OcrCompletion.Copy, "text", Copy) && copied == 1, "OCR automatic copy without exit");
        Check(!CaptureForm.CompleteOcr(OcrCompletion.CopyAndExit, "   ", Copy) && copied == 1, "empty OCR preserves clipboard and editor");
        Check(!CaptureForm.CompleteOcr(OcrCompletion.CopyAndExit, "text", () => false), "failed copy keeps editor");
        Check(CaptureForm.CompleteOcr(OcrCompletion.CopyAndExit, "text", Copy) && copied == 2, "successful copy exits");

        var work = new Rectangle(0, 0, 1920, 1080);
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        foreach (var ocr in new[] { false, true })
        foreach (var area in new[] { new Rectangle(38, 0, 229, 36), new Rectangle(150, 0, 181, 42),
            new Rectangle(0, 0, 181, 42), new Rectangle(1720, 1051, 187, 29) })
        {
            var tools = new AnnotationBar { Scale = scale, OcrMode = ocr, Status = ocr ? "Ctrl+A · Ctrl+C" : "" };
            tools.Layout(area, work.Size);
            var badge = CaptureForm.SelectionBadgeBounds(area, new Size((int)(84 * scale), (int)(24 * scale)), work, tools.Bounds, (int)(10 * scale));
            Check(work.Contains(badge) && !area.IntersectsWith(badge) && !tools.Bounds.IntersectsWith(badge)
                && !tools.Bounds.IntersectsWith(area), $"size label avoids selection and controls {area} {scale} {ocr}");
        }

        var bar = new AnnotationBar { Tool = ToolKind.Step, Color = Color.FromArgb(0, 103, 192) };
        using var canvas = new Bitmap(480, 100);
        using var graphics = Graphics.FromImage(canvas);
        graphics.Clear(Color.White);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var shapes = new List<Shape>();
        for (int i = 0; i < 6; ++i)
        {
            bar.StepStyle = (StepStyle)(i % 3);
            bar.Fill = i < 3;
            bar.StepSequence = i >= 3 ? StepSequence.Uppercase : StepSequence.Decimal;
            var center = new Point(40 + 80 * i, 50);
            var step = (StepShape)bar.StartShape(center, 1.5f);
            Check(step.Number == i + 1 && !step.IsEmpty && AnnotationGeometry.Hit(step, center, 0), "click creates selectable step");
            step.Render(graphics, canvas);
            bar.Steps.Add(shapes, step);
        }
        canvas.Save(Path.Combine(AppContext.BaseDirectory, "steps.png"));
        bar.Steps.Remove(shapes, shapes[^1]);
        Check(bar.Steps.Next == 6 && StepShape.Label(27, StepSequence.Uppercase) == "AA", "step sequence after delete and Z");
        bar.Steps.Next = 2;
        var lower = (StepShape)bar.StartShape(Point.Empty, 1);
        bar.Steps.Add(shapes, lower);
        Check(lower.Number == 2 && bar.Steps.Next == 3, "custom number below previous maximum");
        Check(StepShape.Label(27, StepSequence.Lowercase) == "aa" && StepShape.Label(26, StepSequence.Uppercase) == "Z", "alphabet rollover");
        Check(new[] { 1, 10, 11, 23, 100, 102, 110, 1001 }.Select(n => StepShape.Label(n, StepSequence.Chinese))
            .SequenceEqual(["一", "十", "十一", "二十三", "一百", "一百零二", "一百一十", "一千零一"]), "Chinese step numbering");
        static void Snapshot(Control control, string name)
        {
            using var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            bitmap.Save(Path.Combine(AppContext.BaseDirectory, $"{name}.png"));
        }
        bar.Scale = 1.5f;
        bar.StepStyle = StepStyle.Circle;
        bar.StepSequence = StepSequence.Decimal;
        bar.Fill = true;
        bar.ActiveWidth = 36;
        foreach (var dark in new[] { false, true })
        {
            using var theme = AppTheme.Override(dark);
            using var style = new StepPicker(bar, () => { });
            using var size = new AnnotationSizeSlider(bar, "stepsize");
            size.Changed += value => bar.ActiveWidth = value;
            var suffix = dark ? "dark" : "light";
            Snapshot(style, "styles-" + suffix);
            Snapshot(size, "sizes-" + suffix);
            void Press(Control picker, int x, int y)
            {
                foreach (var name in new[] { "OnMouseDown", "OnMouseUp" })
                    picker.GetType().GetMethod(name, CaptureMembers)!.Invoke(picker,
                        [new MouseEventArgs(MouseButtons.Left, 1, x, y, 0)]);
            }
            Press(style, 120, 116);
            Check(!bar.Fill && bar.StepStyle == StepStyle.Square, "icon grid selects hollow square");
            Press(style, 32, 32);
            Check(bar.Fill && bar.StepStyle == StepStyle.Circle, "icon grid selects filled circle");
            Press(size, 27, 30);
            Check(bar.ActiveWidth == 12, "taper starts with minimum step size");
            Press(size, 318, 76);
            Check(bar.ActiveWidth == 100, "right endpoint is largest");
            Press(size, 172, 76);
            Check(bar.ActiveWidth == 56, "round slider applies intermediate size");
            Press(size, 172, 30);
            Check(bar.ActiveWidth == 56, "taper and thumb share a scale");
            void Key(Keys key) => size.GetType().GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(size, [new Message(), key]);
            Key(Keys.Right);
            Check(bar.ActiveWidth == 57, "right increases size");
            Key(Keys.Left);
            Check(bar.ActiveWidth == 56, "left decreases size");
            Key(Keys.Home);
            Check(bar.ActiveWidth == 12 && size.AccessibilityObject.Value == "12", "minimum step size announced");
            Key(Keys.End);
            Check(bar.ActiveWidth == 100, "end selects maximum");
            void Drag(string name, int x) => size.GetType().GetMethod(name, CaptureMembers)!.Invoke(size,
                [new MouseEventArgs(MouseButtons.Left, 1, x, 76, 0)]);
            Drag("OnMouseDown", 170);
            Drag("OnMouseMove", -90);
            Check(bar.ActiveWidth == 12, "drag clamps beyond left");
            Drag("OnMouseMove", 650);
            Check(bar.ActiveWidth == 100, "drag clamps beyond right");
            Drag("OnMouseUp", 240);
            Check(!size.Capture && bar.ActiveWidth is > 70 and < 80, "release applies final position");
            foreach (var tool in new[] { ToolKind.Pen, ToolKind.Mosaic, ToolKind.Marker, ToolKind.Eraser, ToolKind.Arrow, ToolKind.Rectangle, ToolKind.Ellipse })
            {
                var brush = new AnnotationBar { Scale = 1, Tool = tool, ActiveWidth = 3 };
                using var width = new AnnotationSizeSlider(brush, "width");
                width.Changed += value => brush.ActiveWidth = value;
                Press(width, 18, 51);
                Check(brush.ActiveWidth == 1, $"{tool} left endpoint");
                Press(width, 212, 21);
                Check(brush.ActiveWidth == 100, $"{tool} right endpoint");
            }
            bar.ActiveWidth = 36;
        }
        bar.StepSequence = StepSequence.Chinese;
        bar.Layout(new Rectangle(400, 300, 800, 200), work.Size);
        Check(new[] { "stepsequence", "stepstyle", "stepstart", "stepsize" }.All(id => !bar.ItemBounds(id).IsEmpty)
            && bar.ItemBounds("fill").IsEmpty && bar.ItemBounds("width").IsEmpty, "step toolbar has dedicated controls");
        using (var strip = new Bitmap(bar.Bounds.Width + 10, bar.Bounds.Height + 10))
        using (var g = Graphics.FromImage(strip))
        {
            g.Clear(AppTheme.Current.Window);
            g.TranslateTransform(5 - bar.Bounds.X, 5 - bar.Bounds.Y);
            bar.Render(g);
            strip.Save(Path.Combine(AppContext.BaseDirectory, "stepbar.png"));
        }
        using (var samples = new Bitmap(560, 310))
        using (var g = Graphics.FromImage(samples))
        {
            g.Clear(Color.White);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            foreach (var sequence in Enum.GetValues<StepSequence>())
            {
                bar.StepSequence = sequence;
                var numbers = new[] { 1, 2, 3, 10, 11, 21, 27 };
                for (var i = 0; i < numbers.Length; ++i)
                {
                    var sample = (StepShape)bar.StartShape(new Point(40 + 80 * i, 35 + 60 * (int)sequence), 1.4f);
                    sample.Number = numbers[i];
                    sample.Draw(g);
                }
            }
            samples.Save(Path.Combine(AppContext.BaseDirectory, "sequences.png"));
        }
        var moved = (StepShape)shapes[0].Clone();
        var original = moved.Bounds;
        AnnotationGeometry.Transform(moved, shapes[0], original, new RectangleF(0, 0, 60, 60));
        Check(moved.Center == new Point(30, 30) && moved.Width == 60 && moved.Number == 1, "step resize preserves number");

        foreach (var bounds in new[] { work, new Rectangle(-1280, -100, 1280, 720), new Rectangle(0, 0, 800, 600) })
        {
            var toolbar = new Rectangle(bounds.Left, bounds.Bottom - 120, bounds.Width, 100);
            var comparison = TranslationComparison.Place(bounds, bounds, toolbar, 1.5f);
            Check(bounds.Contains(comparison) && !toolbar.IntersectsWith(comparison) && comparison.Right > bounds.Right - 30,
                "full-screen comparison avoids toolbar");
        }
        foreach (var area in new[] { new Rectangle(100, 100, 650, 470), new Rectangle(1330, 100, 550, 480),
            new Rectangle(25, 40, 1870, 350), new Rectangle(25, 680, 1870, 350) })
        {
            var toolbar = new Rectangle(500, Math.Min(940, area.Bottom + 12), 900, 95);
            var reader = TranslationComparison.Place(work, area, toolbar, 1f);
            Check(work.Contains(reader) && !reader.IntersectsWith(area) && !reader.IntersectsWith(toolbar),
                $"comparison stays outside selection and toolbar when room exists: {area} {reader}");
        }
        using var owner = new Form { ClientSize = new Size(1500, 900), StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        string? copiedText = null;
        var clipboardBusy = false;
        using var panel = new TranslationPanel(1, "en", "zh-CN", writeClipboard: text =>
        {
            if (clipboardBusy) throw new System.Runtime.InteropServices.ExternalException();
            copiedText = text;
        });
        owner.Controls.Add(panel);
        owner.Show();
        panel.BeginTranslation(settings.PreferTranslationComparison);
        panel.SetOriginal("The path follows the river and turns north at the old stone bridge.");
        panel.SetResult(new TranslationResult("小路沿河延伸，到了老石桥便向北转。", "en"));
        Check(owner.OwnedForms.Length == 0, "inline translation stays the default");
        var button = panel.Controls.OfType<FluentToolbarButton>().Single(b => b.Tag is "对照");
        button.PerformClick();
        Application.DoEvents();
        var window = owner.Controls.OfType<TranslationComparison>().Single();
        Check(owner.OwnedForms.Length == 0 && window.FindForm() == owner, "embedded reader never creates a window");
        Check(Descendants(window).OfType<RichTextBox>().Single().Text == panel.ResultText, "comparison opens in full translation reading mode");
        var paired = window.Controls.OfType<Button>().Single(b => b.Tag is "逐段");
        paired.PerformClick();
        var readers = Descendants(window).OfType<RichTextBox>().ToArray();
        Check(readers.Length == 2 && readers.All(r => r.ReadOnly && r.Height > 10 && r.Text.Length > 0), "comparison displays both texts");
        window.Arrange(owner.ClientRectangle, new Rectangle(20, 30, 500, 350), new Rectangle(20, 400, 830, 120));
        Check(window.Left > 520 && owner.ClientRectangle.Contains(window.Bounds), "side reader follows the selected region");
        Check(Descendants(window).OfType<FluentToolbarButton>().Count(b => b.Tag is "收起对照" && b.IconId == "minimize" && b.Visible) == 1,
            "comparison provides one close button");
        Check(window.Controls.OfType<Panel>().All(p => p.BorderStyle == BorderStyle.None), "no nested reader outlines");
        Check(readers.All(r => r.GetPositionFromCharIndex(r.TextLength - 1).Y + r.Font.Height <= r.ClientSize.Height),
            "the sample fits without clipping the last line");
        Snapshot(panel, "translation-toolbar");
        Snapshot(window, "compare");
        using (AppTheme.Override(true)) Snapshot(window, "compare-dark");
        window.ClientSize = new Size(1000, 395);
        Check(readers[0].Top == readers[1].Top && readers[0].Left != readers[1].Left,
            "wide comparison has two columns");
        window.ClientSize = new Size(420, 620);
        Snapshot(window, "compare-narrow");
        Check(readers[0].Top != readers[1].Top, "narrow comparison stacks its cards");
        panel.SetResult(new TranslationResult("更新后的译文", "en"));
        Check(Descendants(window).OfType<RichTextBox>().Any(r => r.Text == "更新后的译文"), "comparison tracks retranslation");
        // Move the manually narrowed test window away from the simulated toolbar before dragging.
        window.Location = new Point(940, 60);
        var header = new Point(16, 28);
        void Pointer(string action, Point pos) => typeof(TranslationComparison).GetMethod(action, CaptureMembers)!
            .Invoke(window, [new MouseEventArgs(MouseButtons.Left, 1, pos.X, pos.Y, 0)]);
        var old = window.Bounds;
        Pointer("OnMouseDown", header);
        Pointer("OnMouseMove", header + new Size(35, 20));
        Pointer("OnMouseUp", header);
        Check(window.Left == old.Left + 35 && window.Top == old.Top + 20, "comparison drag keeps pointer offset");
        var corner = new Point(window.Width - 2, window.Height - 2);
        Pointer("OnMouseDown", corner);
        Pointer("OnMouseMove", corner + new Size(52, -54));
        Pointer("OnMouseUp", corner);
        Check(window.Width == old.Width + 52 && window.Height == old.Height - 54, "comparison resizes by dragging its corner");
        var userBounds = window.Bounds;
        var row = new Rectangle(userBounds.Left - 40, userBounds.Bottom + 12, userBounds.Width + 60, 36);
        var optionsRow = new Rectangle(row.Left, row.Bottom + 6, row.Width / 2, 38);
        var rows = new TranslationComparison.ToolbarRows(row, optionsRow, Rectangle.Empty);
        var obstacle = Rectangle.Union(row, optionsRow);
        window.Arrange(owner.ClientRectangle, Rectangle.Empty, obstacle, rows);
        var grip = new Point(window.Width - 3, window.Height - 3);
        Pointer("OnMouseDown", grip);
        for (var dy = 10; dy <= 100; dy += 10)
        {
            Pointer("OnMouseMove", grip + new Size(0, dy));
            Check(window.Capture && window.Height == userBounds.Height + dy, "corner follows pointer through toolbar");
        }
        Pointer("OnMouseUp", grip + new Size(0, 100));
        bool CardAt(int x, int y) => window.Region!.IsVisible(x - window.Left, y - window.Top);
        Check(!CardAt(window.Left + 40, row.Top + 15) && !CardAt(window.Left + 40, optionsRow.Top + 15),
            "both painted toolbar rows stay above the reader");
        Check(CardAt(window.Left + 40, row.Bottom + 3) && CardAt(window.Right - 30, optionsRow.Top + 15),
            "reader remains visible in gaps and past shorter rows");
        var enlarged = window.Bounds;
        window.Arrange(owner.ClientRectangle, new Rectangle(200, 250, 90, 120), obstacle, rows);
        Check(window.Bounds == enlarged, "layout does not displace manually overlapping comparison");
        window.Arrange(owner.ClientRectangle, Rectangle.Empty, Rectangle.Empty);
        Check(window.Bounds == enlarged && CardAt(window.Left + 40, row.Top + 15), "toolbar movement restores covered content");
        window.Arrange(owner.ClientRectangle, Rectangle.Empty, obstacle, rows);
        Pointer("OnMouseDown", header);
        Pointer("OnMouseMove", header - new Size(0, 32));
        Check(window.Capture && window.Top == enlarged.Top - 32 && !CardAt(window.Left + 40, row.Top + 15),
            "title drag crosses toolbar without releasing capture");
        Pointer("OnMouseUp", header);
        userBounds = window.Bounds;
        panel.ComparisonViewport = () => owner.ClientRectangle;
        panel.ComparisonArea = () => new Rectangle(10, 50, 200, 310);
        panel.ComparisonObstacle = () => new Rectangle(10, 400, 350, 80);
        panel.BeginTranslation(false);
        Check(window.Visible && window.Bounds == userBounds && panel.Comparing && panel.ResultText.Length == 0,
            "new selection keeps manual comparison, clears stale result and preserves manual bounds");
        panel.SetOriginal("One\nTwo");
        panel.SetResult(new TranslationResult("一\n二", "en"),
            [new TranslationPair("One", "一", new RectangleF(5, 10, 80, 30)), new TranslationPair("Two", "二", new RectangleF(5, 42, 80, 30))]);
        var cells = Descendants(window).OfType<RichTextBox>().ToArray();
        Check(cells.Length == 4 && window.Bounds == userBounds, "paragraphs and window geometry survive a new result");
        typeof(Control).GetMethod("OnMouseEnter", CaptureMembers)!.Invoke(cells[1], [EventArgs.Empty]);
        Check(panel.Highlight == new RectangleF(5, 10, 80, 30), "hover maps a translated paragraph to image coordinates");
        panel.CollapseComparison();
        Check(!window.Visible && panel.Highlight.IsEmpty && panel.Comparing, "collapse clears highlight but keeps comparison mode");
        button.PerformClick();
        Check(window.Visible && window.Bounds == userBounds, "expand preserves reader geometry");
        var longText = string.Join(Environment.NewLine, Enumerable.Repeat("窗外下起了小雨，图书馆里依然安静。", 30));
        panel.SetResult(new TranslationResult(longText, "en"));
        window.Controls.OfType<Button>().Single(b => b.Tag is "整篇").PerformClick();
        var whole = Descendants(window).OfType<RichTextBox>().Single();
        var scroll = (TranslationReader)whole.Parent!;
        Check(!scroll.HorizontalScroll.Visible, "reader never scrolls horizontally when long text wraps");
        Check(scroll.VerticalScroll.Visible && whole.GetPositionFromCharIndex(whole.TextLength - 1).Y < whole.Height,
            "long results share a scrollable surface without truncating the final line");
        scroll.AutoScrollPosition = new Point(0, 100);
        var offset = scroll.AutoScrollPosition;
        panel.CollapseComparison();
        button.PerformClick();
        Check(offset.Y < 0 && scroll.AutoScrollPosition == offset, "collapse preserves the reading position");
        var beforeZoom = whole.Font.Size;
        var dirty = new List<Rectangle>();
        void TrackDamage(object? sender, InvalidateEventArgs e) => dirty.Add(e.InvalidRect);
        owner.Invalidated += TrackDamage;
        Pointer("OnMouseDown", header);
        for (var i = 0; i < 8; i++)
        {
            var previous = window.Bounds;
            dirty.Clear();
            Pointer("OnMouseMove", header - new Size(8, 5));
            Check(window.Left == previous.Left - 8 && dirty.Any(r => r.Contains(previous.Right - 3, previous.Bottom - 3)),
                "each drag frame repaints the exposed scrollbar strip");
        }
        Pointer("OnMouseUp", header);
        owner.Invalidated -= TrackDamage;
        Check(!scroll.HorizontalScroll.Visible && scroll.AutoScrollPosition == offset, "dragging retains scroll position");
        var copyButtons = window.Controls.OfType<FluentToolbarButton>().Where(b => b.Tag is "复制原文" or "复制双语" or "复制译文").ToArray();
        Check(copyButtons.Length == 3, "all copy actions use shared feedback controls");
        string? Feedback(FluentToolbarButton control) =>
            (string?)typeof(FluentToolbarButton).GetField("_feedback", CaptureMembers)!.GetValue(control);
        copyButtons[2].PerformClick();
        Check(Feedback(copyButtons[2]) == UiText.T("已复制") && copiedText == longText,
            "the translated text copy button confirms the actual clipboard result");
        void Pump(int ms)
        {
            var end = Environment.TickCount64 + ms;
            while (Environment.TickCount64 < end) { Application.DoEvents(); Thread.Sleep(5); }
        }
        Pump(280);
        Snapshot(window, "compare-feedback");
        copyButtons[1].PerformClick();
        Check(copiedText == "One\nTwo" + Environment.NewLine + longText && Feedback(copyButtons[1]) == UiText.T("已复制"),
            "bilingual copy confirms both texts");
        copyButtons[0].PerformClick();
        Check(copiedText == "One\nTwo" && Feedback(copyButtons[0]) == UiText.T("已复制"), "original copy confirms original text");
        clipboardBusy = true;
        copyButtons[0].PerformClick();
        Check(Feedback(copyButtons[0]) == UiText.T("复制失败，请重试"), "busy clipboard replaces previous success");
        Pump(1350);
        Check(copyButtons.All(b => Feedback(b) is null), "copy feedback expires without changing button labels");
        Snapshot(window, "compare-scrolled");
        if (Environment.GetEnvironmentVariable("SNIPLITE_TEST_READER_PIXELS") == "1")
            VerifyExposedPixels(owner, window, Pointer, Pump);
        window.Controls.OfType<Button>().Single(b => b.Tag is "+").PerformClick();
        Check(whole.Font.Size > beforeZoom, "reader zoom updates the text");
        panel.Hide();
        Check(window.IsDisposed, "leaving translation closes comparison");
        panel.Show();
        panel.BeginTranslation(true);
        Check(owner.Controls.OfType<TranslationComparison>().Single().Visible, "default comparison appears before OCR finishes");
        panel.SetOriginal("Sentence");
        panel.SetResult(new TranslationResult("句子", "en"));
        var auto = owner.Controls.OfType<TranslationComparison>().Single();
        Check(auto.Visible && button.Selected, "comparison preference opens a single window");
        Descendants(auto).OfType<FluentToolbarButton>().Single(b => b.Tag is "收起对照").PerformClick();
        panel.SetResult(new TranslationResult("句子", "en"));
        Check(!auto.Visible && !button.Selected && panel.Comparing, "refresh respects manual dismissal");
    }
}
