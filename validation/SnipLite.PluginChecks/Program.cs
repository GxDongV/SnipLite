using System.Drawing.Imaging;
using System.Text.Json;
using SnipLite;
using SnipLite.Plugins;
using SnipLite.Plugin.Abstractions;
using SnipLite.ScrollCapture;

namespace SnipLiteChecks;

internal static class Program
{
    private static int _checks;
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
        _checks++;
    }
    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); AppTheme.Refresh();
        if (args.Length is 2 or 3 && args[0] == "--recorder-package")
            return RecorderIntegration.Run(Path.GetFullPath(args[1]), args.Length == 3 ? Path.GetFullPath(args[2]) : null);
        if (args is ["--recorder-benchmark", var recorderPackage]) return RecorderIntegration.Run(Path.GetFullPath(recorderPackage), benchmark: true);
        if (args.Contains("--demo")) { Application.Run(new ScrollDemo()); return 0; }
        try
        {
            if (args.Contains("--scroll-progress"))
            {
                ProgressPreviewPaint();
                ScrollReviewSession();
                Console.WriteLine($"PASS: {_checks} scrolling preview checks.");
                return 0;
            }
            if (args.Contains("--capture-colors"))
            {
                CaptureColors();
                Console.WriteLine($"PASS: {_checks} screen capture color checks.");
                return 0;
            }
            if (args.Contains("--bundled-scroll-smoke"))
            {
                BundledScrollSmoke();
                Console.WriteLine($"PASS: {_checks} bundled scroll capture checks.");
                return 0;
            }
            if (args.Contains("--text-resize"))
            {
                TextAnnotationResize();
                TextAnnotationHandles();
                Console.WriteLine($"PASS: {_checks} text resize checks.");
                return 0;
            }
            if (args.Contains("--toolbar-icons"))
            {
                ToolbarIcons();
                Console.WriteLine($"PASS: {_checks} toolbar icon checks.");
                return 0;
            }
            if (args.Contains("--preferences-reflow"))
            {
                PreferencesReflow();
                Console.WriteLine($"PASS: {_checks} preferences reflow checks.");
                return 0;
            }
            if (args.Contains("--toolbar-layout"))
            {
                ToolbarLayout();
                Console.WriteLine($"PASS: {_checks} toolbar layout checks.");
                return 0;
            }
            if (args.Contains("--recognition-contrast"))
            {
                RecognitionContrast();
                Console.WriteLine($"PASS: {_checks} recognition contrast checks.");
                return 0;
            }
            if (args.Contains("--capture-keyboard"))
            {
                CaptureKeyboard();
                Console.WriteLine($"PASS: {_checks} capture toolbar keyboard checks.");
                return 0;
            }
            if (args.Contains("--preferences-navigation"))
            {
                PreferencesNavigation();
                Console.WriteLine($"PASS: {_checks} preferences navigation checks.");
                return 0;
            }
            if (args.Contains("--translation-panel"))
            {
                CancelledTranslatorSelection();
                TranslationPanelCorners();
                TranslationLanguageScrolling();
                PreferencesChooserSelection();
                AnnotationChooserSelection();
                RecognitionCardCorners();
                Console.WriteLine($"PASS: {_checks} rounded surface checks.");
                return 0;
            }
            if (args.Contains("--magnifier-motion"))
            {
                MagnifierScreenEdges();
                MagnifierFollowsPointerOverChild();
                Console.WriteLine($"PASS: {_checks} magnifier checks.");
                return 0;
            }
            if (args.Contains("--capture-badge"))
            {
                CaptureHoverPaintDamage();
                CaptureHoverSizeBadge();
                Console.WriteLine($"PASS: {_checks} hover badge checks.");
                return 0;
            }
            if (args.Contains("--ui-motion"))
            {
                CaptureFrameDeadlines();
                CaptureHoverPaintDamage();
                CaptureHoverSizeBadge();
                MagnifierScreenEdges();
                CaptureHoverAcrossFileRows();
                CaptureHoverAcrossWindows();
                CaptureHoverSkipsUndrawnLayers();
                CaptureHoverExpandsGraduallyFromElement();
                CaptureNativeTargetSnapshot();
                CaptureTargetRecognition();
                CaptureAutomationCachesSiblingBounds();
                CaptureMotionGeometry();
                PreferencesMotionLayout();
                MagnifierFollowsPointerOverChild();
                Console.WriteLine($"PASS: {_checks} UI motion checks.");
                return 0;
            }
            if (args.Contains("--recognition-status"))
            {
                RecognitionStatusWidth();
                Console.WriteLine($"PASS: {_checks} recognition status checks.");
                return 0;
            }
            if (args.Contains("--pin-desktop"))
            {
                PinDesktopChecks();
                Console.WriteLine($"PASS: {_checks} pin desktop checks.");
                return 0;
            }
            if (args.Contains("--live-overlay-capture"))
            {
                ScrollOverlayCapture();
                Console.WriteLine($"PASS: {_checks} live overlay capture checks.");
                return 0;
            }
            if (args.Contains("--alignment-diagnostics"))
            {
                Algorithms();
                FixedEdgeMatching();
                AlignmentDiagnostics();
                SparseOverlapMatching();
                DistantRivalAfterNearbyVerification();
                ScrollUi();
                Console.WriteLine($"PASS: {_checks} scrolling alignment and UI checks.");
                return 0;
            }
            CaptureColors();
            Algorithms();
            FixedEdgeMatching();
            IconAssets();
            ToolbarIcons();
            Plugins().GetAwaiter().GetResult();
            BundledPlugin();
            PluginPackageLifecycle();
            if (args.Contains("--live-catalog")) LivePluginCatalog().GetAwaiter().GetResult();
            InstallerChecks().GetAwaiter().GetResult();
            AlignmentDiagnostics();
            SparseOverlapMatching();
            DistantRivalAfterNearbyVerification();
            CaptureLifecycle();
            ScrollModePreference();
            ScrollTargetRecovery();
            ScrollUi();
            ProgressPreviewPaint();
            PreviewUi();
            PreviewForeground();
            TextCaret();
            TextAnnotationResize();
            TextAnnotationHandles();
            PreferencesIntegration();
            PreferencesNavigation();
            CaptureKeyboard();
            PinDesktopChecks();
            TranslationPanelCorners();
            TranslationLanguageScrolling();
            PreferencesChooserSelection();
            AnnotationChooserSelection();
            RecognitionCardCorners();
            RecognitionStatusWidth();
            RecognitionContrast();
            ToolbarLayout();
            PreferencesReflow();
            Console.WriteLine($"PASS: {_checks} plugin and scrolling-capture checks."); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    private static void PreferencesReflow()
    {
        Check(new AppSettings().InterfaceFontSize == 10, "default interface text is 10 pt (13.3 logical px)");
        var settings = new AppSettings { InterfaceFont = "Segoe UI", InterfaceFontSize = 11 };
        using var baseline = new AnnotationBar().CreateInterfaceFont();
        using var translated = new TranslationPanel(1, "en", "zh-CN", typography: new InterfaceTypography("Segoe UI", 11, 1.5f));
        using var result = new RecognitionResultForm("Result", settings);
        Check(baseline.Unit == GraphicsUnit.Pixel && baseline.Size >= 13, "capture uses shared logical font size");
        Check(translated.Font.Name == "Segoe UI" && Math.Abs(translated.Font.Size - 22) < .1,
            "translation follows user font and Windows text scale independently of DPI");
        Check(result.Font.Name == "Segoe UI" && result.Font.SizeInPoints >= 11,
            "recognition result follows the configured font");
        using var largeResult = new RecognitionResultForm("Result", new AppSettings { InterfaceFontSize = 24 });
        largeResult.Show();
        var labels = Descendants(largeResult).OfType<Label>().ToArray();
        Check(labels.All(label => label.Height >= label.Font.Height), "large recognition labels have room for their text");
        var resultCard = Descendants(largeResult).OfType<FluentCard>().Single();
        var resultTitle = labels.MaxBy(label => label.Font.Size)!;
        Check(resultCard.Top > resultTitle.Parent!.Top + resultTitle.Bottom, "the result card follows the scaled header");

        foreach (var language in new[] { "zh-CN", "de", "fr" })
        {
            using var form = new PreferencesForm(new AppSettings { DisplayLanguage = language, InterfaceFontSize = 13 });
            form.Show();
            Application.DoEvents();
            var row = Descendants(form).OfType<FluentSettingRow>().First();
            var caption = row.Controls.OfType<Label>().First();
            var field = row.Controls.OfType<Button>().First();
            form.ClientSize = new Size((int)(760 * form.DeviceDpi / 96f), form.ClientSize.Height);
            Application.DoEvents();
            Check(row.Right <= row.Parent!.ClientSize.Width, $"narrow {language} preferences fit the viewport");
            Check(field.Top >= caption.Bottom && field.Right <= row.Width, $"large {language} labels stack above the field");
            Check(row.Parent.Controls.OfType<FluentSettingRow>().Where(other => other != row)
                .All(other => !other.Bounds.IntersectsWith(row.Bounds)), "growing rows reserve vertical space");
            form.ClientSize = new Size((int)(1160 * form.DeviceDpi / 96f), form.ClientSize.Height);
            Application.DoEvents();
            Check(row.Controls.Contains(field) && field.Left >= caption.Right && field.Top < caption.Bottom,
                "wide preferences restore two columns without recreating the field");
        }
    }

    private static void ToolbarLayout()
    {
        foreach (var scale in new[] { 1f, 1.5f, 2f })
        {
            var screen = new Size((int)(900 * scale), (int)(720 * scale));
            var selection = new Rectangle(30, screen.Height - 210, 200, 180);
            var bar = new AnnotationBar { Scale = scale, Tool = ToolKind.Text };
            bar.Layout(selection, screen);
            var swatches = bar.Items.Where(item => item.Id.Length > 5 && char.IsDigit(item.Id[5]) &&
                item.Id.StartsWith("color", StringComparison.Ordinal)).ToArray();
            Check(swatches.Length == 16 && swatches.Select(tile => tile.Rect.Top).Distinct().Count() == 2
                && swatches.Select(tile => tile.Rect.Left).Distinct().Count() == 8,
                "sixteen common colors fit into eight columns and two rows");
            Check(bar.OptionsBounds.Height == (int)Math.Round(44 * scale), "the palette keeps the original options row height");
            var first = swatches[0];
            Check(first.Rect.Width == (int)Math.Round(22 * scale) && first.Rect.Height == (int)Math.Round(20 * scale),
                "compact color tiles keep a 22 by 20 logical pixel target");
            var current = bar.ItemBounds("colorcur");
            Check(current.Width == current.Height && current.Height == 2 * first.Rect.Height && current.Right < first.Rect.Left,
                "the square current color stands to the left and spans the height of two tiles");
            Check(bar.HitTest(first.Rect.Location) == first.Id &&
                bar.HitTest(new Point(first.Rect.Right, first.Rect.Top)) is null, "adjacent swatches are separated by an empty hit gap");
            using (var image = new Bitmap(screen.Width, screen.Height))
            {
                using var graphics = Graphics.FromImage(image);
                bar.Render(graphics);
                var surface = AppTheme.Current.Card.ToArgb();
                // The first hit-box row can overlap the antialiased toolbar outline at 100%.
                var sampleInset = (int)Math.Round(scale);
                var swatchEdge = image.GetPixel(first.Rect.Left + first.Rect.Width / 2, first.Rect.Top + sampleInset).ToArgb();
                var currentEdge = image.GetPixel(current.Left + current.Width / 2, current.Top + sampleInset).ToArgb();
                var last = swatches[^1].Rect;
                var trailingEdge = image.GetPixel(last.Right - 1, last.Top + last.Height / 2).ToArgb();
                Check(swatchEdge == surface && currentEdge == surface && trailingEdge == surface,
                    $"the swatches have inner padding at {scale:P0}");
                Check(image.GetPixel(first.Rect.Left + first.Rect.Width / 2, first.Rect.Top + first.Rect.Height / 2).ToArgb()
                    == AnnotationBar.Palette[0].ToArgb(), "the swatch still displays its color");
            }
            Check(bar.Bounds.Bottom < selection.Top && bar.Bounds.Right <= screen.Width,
                "near the bottom edge the toolbar fits above the selection on a narrow display");

            screen.Width = (int)(420 * scale);
            bar.Layout(selection, screen);
            Check(bar.OptionsBounds.Height == (int)Math.Round(44 * scale) && bar.OptionsBounds.Right <= screen.Width,
                "the inline palette uses fewer columns within the same height on a narrow display");

            var compactScreen = new Size((int)(240 * scale), screen.Height);
            bar.Layout(selection, compactScreen);
            var compactCurrent = bar.ItemBounds("colorcur");
            Check(!compactCurrent.IsEmpty && compactCurrent.Right <= compactScreen.Width && bar.ItemBounds("customcolor").IsEmpty,
                "custom colors are reachable directly from the current color on a very narrow display");
            bar.Layout(selection, screen);

            bar.EnterAction = CaptureAction.Copy;
            bar.Layout(selection, screen);
            Check(bar.ItemBounds("copy").Width == 34 * scale && bar.EnterActionLabel("copy") is not null,
                "Copy is icon-sized and exposes its configured Enter shortcut");
            bar.EnterAction = CaptureAction.Pin;
            bar.Layout(selection, screen);
            Check(bar.ItemBounds("copy").Width == 34 * scale && bar.ItemBounds("pin").Width == 34 * scale
                && bar.EnterActionLabel("pin") is not null && bar.EnterActionLabel("copy") is null,
                "the Enter hint moves to Pin without widening the toolbar");
            bar.EnterAction = CaptureAction.QuickSave;
            bar.Layout(selection, screen);
            Check(!bar.ItemBounds("quicksave").IsEmpty && bar.EnterActionLabel("copy") is null,
                "Quick Save gets its own Enter action, distinct from Copy and Save As");
        }
    }

    private static void RecognitionContrast()
    {
        static double Luminance(Color color)
        {
            static double Linear(byte n)
            {
                var value = n / 255d;
                return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
            }
            return .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);
        }

        static double Ratio(Color a, Color b)
        {
            var first = Luminance(a);
            var second = Luminance(b);
            return (Math.Max(first, second) + .05) / (Math.Min(first, second) + .05);
        }

        foreach (var dark in new[] { false, true })
        {
            using var theme = AppTheme.Override(dark);
            foreach (var accent in new[] { AnnotationBar.DefaultAccent, Color.Gold, Color.DarkSlateBlue })
            {
                var bar = new AnnotationBar { Accent = accent, Status = "QR code", ResultCopyVisible = true };
                var screen = new Size(900, 600);
                bar.Layout(new Rectangle(100, 80, 500, 300), screen);
                using var image = new Bitmap(screen.Width, screen.Height);
                using var graphics = Graphics.FromImage(image);
                bar.Render(graphics);
                var button = bar.ItemBounds("resultcopy");
                var surface = image.GetPixel(button.Left + 7, button.Top + button.Height / 2);
                Check(Ratio(surface, AppTheme.Current.OnAccent) >= 4.5,
                    $"rendered inline copy satisfies 4.5:1 with {accent.Name} in {(dark ? "dark" : "light")} mode");
            }

            using var form = new RecognitionResultForm("12345");
            var copy = (Button)form.AcceptButton!;
            Check(Ratio(copy.BackColor, copy.ForeColor) >= 4.5, "result copy is readable");
            Check(Ratio(copy.FlatAppearance.MouseOverBackColor, copy.ForeColor) >= 4.5, "result copy remains readable while hovered");
            Check(Ratio(copy.FlatAppearance.MouseDownBackColor, copy.ForeColor) >= 4.5, "result copy remains readable while pressed");
        }
    }

    private static void RecognitionStatusWidth()
    {
        var selection = new Rectangle(120, 90, 600, 300);
        var screen = new Size(1600, 900);
        foreach (var scale in new[] { 1f, 1.25f, 1.5f })
        {
            using var translation = new TranslationPanel(scale, "en", "zh-CN");
            var gap = (int)Math.Round(4 * scale);
            var bar = new AnnotationBar { Tool = ToolKind.Rectangle, Scale = scale, Status = "No QR code found" };
            bar.Layout(selection, screen);
            var shortMessage = bar.MessageBounds;
            Check(bar.OptionsBounds.Top - bar.MainBounds.Bottom == gap &&
                shortMessage.Top - bar.OptionsBounds.Bottom == gap,
                "the annotation options and QR hint have matching gaps between rows");
            Check(shortMessage.Height == translation.Height && bar.OptionsBounds.Height == translation.Height,
                "QR, translation and annotation options rows match in height");
            Check(shortMessage.Width < bar.MainBounds.Width && shortMessage.Left == bar.MainBounds.Left,
                "a short QR hint fits its text and aligns with the toolbar");
            bar.Status = "No QR code or barcode found. Adjust the selection and try again.";
            bar.Layout(selection, screen);
            Check(bar.MessageBounds.Width > shortMessage.Width && bar.MessageBounds.Width < bar.MainBounds.Width,
                "a longer QR hint grows without filling the toolbar");

            bar.Status = "https://example.test";
            bar.ResultCopyVisible = true;
            bar.Layout(selection, screen);
            var copy = bar.ItemBounds("resultcopy");
            Check(!copy.IsEmpty && bar.MessageBounds.Contains(copy) && bar.MessageBounds.Width < bar.MainBounds.Width,
                "a compact QR result keeps its copy button inside");

            var ocr = new AnnotationBar { Scale = scale, OcrMode = true, OcrCopyVisible = true, Status = "Select text to copy" };
            ocr.Layout(selection, screen);
            var ocrCopy = ocr.ItemBounds("ocrtextcopy");
            Check(ocr.MessageBounds.Height == translation.Height && ocr.MessageBounds.Top - ocr.MainBounds.Bottom == gap,
                "the OCR hint matches the translation panel height and spacing");
            Check(!ocrCopy.IsEmpty && ocrCopy.Height == copy.Height &&
                ocrCopy.Top - ocr.MessageBounds.Top == copy.Top - bar.MessageBounds.Top,
                "the OCR and QR copy buttons match in height and vertical alignment");

            bar.Status = new string('W', 1024);
            var narrowScreen = new Size(420, 900);
            bar.Layout(selection, narrowScreen);
            Check(bar.MessageBounds.Right <= narrowScreen.Width - 2 &&
                bar.MessageBounds.Contains(bar.ItemBounds("resultcopy")),
                "long QR results stay within the viewport and keep the copy action");
        }
    }

    private const System.Reflection.BindingFlags CaptureMembers =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

    private static T HoverMotionValue<T>(CaptureForm capture, string name)
    {
        var motion = typeof(CaptureForm).GetField("_hoverOutline", CaptureMembers)!.GetValue(capture)!;
        return (T)motion.GetType().GetProperty(name)!.GetValue(motion)!;
    }

    private static void SampleHoverMotion(CaptureForm capture, Rectangle target, long timestamp)
    {
        var type = typeof(CaptureForm);
        var motion = type.GetMethod("PlanHoverOutline", CaptureMembers)!.Invoke(capture, [target, timestamp])!;
        var frame = motion.GetType().GetMethod("FrameAt")!.Invoke(motion, [timestamp])!;
        type.GetMethod("CommitHoverOutline", CaptureMembers)!.Invoke(capture, [motion, frame, timestamp]);
    }

    private static void CaptureColors()
    {
        using var source = new Bitmap(6, 4, PixelFormat.Format32bppRgb);
        var original = new[] { Color.Black, Color.FromArgb(13, 11, 12), Color.FromArgb(14, 11, 12), Color.White };
        for (var x = 0; x < original.Length; x++) source.SetPixel(x + 1, 2, original[x]);
        var bitmap = source.GetHbitmap();
        var dc = CreateCompatibleDC(0);
        try
        {
            Check(dc != 0, "create a native source DC");
            var previous = SelectObject(dc, bitmap);
            Check(previous != 0 && previous != -1, "select the native source bitmap");
            try
            {
                using var captured = ScreenCapture.CaptureFromDc(dc, new Rectangle(1, 2, 4, 1));
                using var png = new MemoryStream();
                captured.Save(png, ImageFormat.Png);
                png.Position = 0;
                using var saved = new Bitmap(png);
                for (var x = 0; x < original.Length; x++)
                    Check(saved.GetPixel(x, 0).ToArgb() == original[x].ToArgb(), $"screen capture preserves {original[x]} in PNG");
            }
            finally { SelectObject(dc, previous); }
        }
        finally
        {
            if (dc != 0) DeleteDC(dc);
            DeleteObject(bitmap);
        }
    }

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint dc);

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint dc, nint value);

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint dc);

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint value);

    private static void CaptureFrameDeadlines()
    {
        var type = typeof(CaptureForm).Assembly.GetType("SnipLite.CaptureFrameScheduler");
        Check(type is not null, "capture has a refresh-rate frame scheduler");
        var next = type!.GetMethod("NextFrame", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        long Deadline(long previous, long period, long now) => (long)next.Invoke(null, [previous, period, now])!;
        Check(Deadline(100, 16, 104) == 116, "a normal frame uses the next display period");
        Check(Deadline(100, 8, 130) == 132, "a late high-refresh frame skips expired deadlines");
        Check(Deadline(100, 8, 124) == 132, "the next requested deadline is strictly in the future");
    }

    private static void CaptureHoverPaintDamage()
    {
        var viewport = new Rectangle(0, 0, 800, 600);
        var before = new Rectangle(20, 20, 550, 300);
        var next = new Rectangle(25, 30, 550, 300);
        using var changed = CaptureForm.CreateHoverDamage(before, next, viewport, 3, Rectangle.Empty, Rectangle.Empty);
        Check(changed.IsVisible(22, 100) && changed.IsVisible(571, 100)
            && changed.IsVisible(26, 100) && !changed.IsVisible(280, 180),
            "the changed coverage and borders repaint while the shared interior stays untouched");

        using var separated = CaptureForm.CreateHoverDamage(new Rectangle(1, 1, 100, 100), new Rectangle(650, 430, 90, 120),
            viewport, 3, new Rectangle(120, 10, 98, 25), new Rectangle(650, 395, 82, 25));
        Check(separated.IsVisible(218, 34) && separated.IsVisible(650, 420),
            "a hover jump repaints the antialiased edges of the old and new size badges");
        Check(separated.IsVisible(0, 0) && separated.IsVisible(670, 440)
            && !separated.IsVisible(400, 300) && !separated.IsVisible(-1, -1),
            "a long hover jump leaves the screen between its two openings untouched");
    }

    private static void CaptureHoverSizeBadge()
    {
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using var capture = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            ShowCrosshair = false, AutoMagnifier = false, DetectWindows = false, DetectElements = false
        });
        capture.ClientSize = screen.Size;
        _ = capture.Handle;
        var type = typeof(CaptureForm);
        var setTarget = type.GetMethod("SetHoverTarget", CaptureMembers)!;
        var present = type.GetMethod("PresentCaptureFrame", CaptureMembers)!;
        var selection = type.GetField("_selection", CaptureMembers)!;
        var badge = type.GetField("_selectionSizeBadge", CaptureMembers)!;
        var draw = type.GetMethod("DrawSelectionBadge", CaptureMembers)!;
        using var image = new Bitmap(800, 500);
        using var graphics = Graphics.FromImage(image);
        Rectangle PaintBadge()
        {
            graphics.Clear(Color.Black);
            draw.Invoke(capture, [graphics]);
            return (Rectangle)badge.GetValue(capture)!;
        }
        var initial = PaintBadge();
        foreach (var target in new[] { new Rectangle(150, 180, 78, 42), new Rectangle(360, 310, 320, 120), Rectangle.Empty })
        {
            setTarget.Invoke(capture, [target]);
            present.Invoke(capture, null);
            var visible = Rectangle.Round((RectangleF)type.GetField("_hoverOutlineFrame", CaptureMembers)!.GetValue(capture)!);
            var current = PaintBadge();
            Check(visible.IsEmpty ? current == initial : current.Left == visible.Left && current.Bottom < visible.Top,
                "the size badge follows the displayed hover frame and returns to the default position when it clears");
            Check((Rectangle)selection.GetValue(capture)! == Rectangle.Empty, "previewing a size does not select a region");
            if (visible.IsEmpty) continue;
            using var preview = image.Clone(current, image.PixelFormat);

            // Keep the previous frame and erase only what a hover update would repaint.
            using var damage = CaptureForm.CreateHoverDamage(visible, Rectangle.Empty, new Rectangle(Point.Empty, image.Size),
                3, current, initial);
            graphics.FillRegion(Brushes.Black, damage);
            var around = Rectangle.Intersect(Rectangle.Inflate(current, 3, 3), new Rectangle(Point.Empty, image.Size));
            Check(Enumerable.Range(around.Top, around.Height).All(y => Enumerable.Range(around.Left, around.Width).All(x =>
                image.GetPixel(x, y).ToArgb() == Color.Black.ToArgb())),
                "moving the hover badge leaves no residual pixels along its edges");

            selection.SetValue(capture, visible);
            Check(PaintBadge() == current, "hover and manual selection have the same badge bounds");
            Check(Enumerable.Range(0, current.Height).All(y => Enumerable.Range(0, current.Width).All(x =>
                preview.GetPixel(x, y) == image.GetPixel(current.X + x, current.Y + y))),
                "the hover label displays the exact same dimensions as a manual selection of the displayed frame");
            selection.SetValue(capture, Rectangle.Empty);
        }

        var pressed = type.GetField("_sizeBadgePressed", CaptureMembers)!;
        pressed.SetValue(capture, true);
        setTarget.Invoke(capture, [new Rectangle(160, 200, 80, 65)]);
        present.Invoke(capture, null);
        Check(PaintBadge() == initial, "a late hit cannot move a pressed size badge before mouse-up");
        pressed.SetValue(capture, false);
        present.Invoke(capture, null);
        Check(PaintBadge() != initial, "preview updates resume after the size badge is released");
    }

    private static void CaptureHoverAcrossFileRows()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        var settings = new AppSettings
        {
            ShowCrosshair = false, AutoMagnifier = false, DetectWindows = false, DetectElements = false, CopyAfterCapture = false
        };
        using var capture = new CaptureForm(screen, CaptureMode.Snip, settings);
        capture.Show();
        var type = typeof(CaptureForm);
        var setTarget = type.GetMethod("SetHoverTarget", flags)!;
        var mouseDown = type.GetMethod("OnMouseDown", flags)!;
        var mouseUp = type.GetMethod("OnMouseUp", flags)!;
        var mouseMove = type.GetMethod("OnMouseMove", flags)!;
        var hover = type.GetField("_hoverTarget", flags)!;
        var selection = type.GetField("_selection", flags)!;
        var confirmed = type.GetField("_hasSelection", flags)!;
        var first = new Rectangle(50, 60, 280, 24);
        var second = new Rectangle(50, 88, 280, 24);
        var folder = new Rectangle(40, 40, 286, 400);
        using var frame = new Bitmap(680, 455);
        using var drawing = Graphics.FromImage(frame);
        using var paint = new PaintEventArgs(drawing, new Rectangle(Point.Empty, frame.Size));
        var render = type.GetMethod("OnPaint", flags)!;
        var tick = type.GetMethod("PresentCaptureFrame", flags)!;
        void Present()
        {
            tick.Invoke(capture, null);
            render.Invoke(capture, [paint]);
        }
        var drawingRegion = type.GetField("_hoverOutlineFrame", flags)!;
        Rectangle VisibleOutline() => Rectangle.Round((RectangleF)drawingRegion.GetValue(capture)!);
        using (var source = Graphics.FromImage((Bitmap)type.GetField("_screenshot", flags)!.GetValue(capture)!))
        {
            source.Clear(Color.White);
            source.FillRectangle(Brushes.CornflowerBlue, 170, second.Top, 18, second.Height);
        }
        var pointer = type.GetField("_cursor", flags)!;
        pointer.SetValue(capture, new Point(62, first.Bottom + 2));
        setTarget.Invoke(capture, [first]);
        Present();
        setTarget.Invoke(capture, [folder]);
        Check((Rectangle)hover.GetValue(capture)! == folder, "hover immediately reflects a parent hit in the gap");
        render.Invoke(capture, [paint]);
        Check(VisibleOutline() == first && frame.GetPixel(345, 74).ToArgb() != Color.White.ToArgb(),
            "a gap that survives a paint keeps the parent area dim");
        setTarget.Invoke(capture, [second]);
        Check((Rectangle)hover.GetValue(capture)! == second, "the next file row immediately replaces the parent hit");
        Present();
        Check(UiTransition.Enabled
            ? VisibleOutline().Top > first.Top && VisibleOutline().Top < second.Top
            : VisibleOutline() == second, "the first paint already shows an intermediate frame toward the next row");
        if (UiTransition.Enabled)
        {

            var frequency = System.Diagnostics.Stopwatch.Frequency;
            var start = HoverMotionValue<long>(capture, "Started");
            var half = start + frequency * 101 / 2000;
            SampleHoverMotion(capture, second, half);
            var intermediate = VisibleOutline();
            Check(Math.Abs(intermediate.Top - (first.Top + 0.75 * (second.Top - first.Top))) <= 1
                && intermediate.Size == second.Size,
                "the 101 ms ease-out covers three quarters of the distance at half time");
            setTarget.Invoke(capture, [folder]);
            setTarget.Invoke(capture, [second]);
            render.Invoke(capture, [paint]);
            Check(HoverMotionValue<Rectangle>(capture, "Target") == second,
                "a temporary parent hit between frames never becomes a paint destination");
            var third = new Rectangle(50, 116, 280, 24);
            var fourth = new Rectangle(50, 144, 280, 24);
            var fast = half;
            foreach (var row in new[] { third, fourth, new Rectangle(50, 172, 280, 24), new Rectangle(50, 200, 280, 24) })
            {
                var previous = VisibleOutline();
                fast += frequency * 16 / 1000;
                SampleHoverMotion(capture, row, fast);
                var advance = (VisibleOutline().Top - previous.Top) / (double)(row.Top - previous.Top);
                Check(advance >= 0.25 && advance < 0.5,
                    "a fast retarget uses the elapsed frame time for a visible step toward the latest row");
            }
            var beforeReverse = VisibleOutline();
            fast += frequency * 16 / 1000;
            SampleHoverMotion(capture, first, fast);
            Check(VisibleOutline().Top < beforeReverse.Top && VisibleOutline().Top > first.Top,
                "reversing immediately draws an intermediate frame toward the new row");
            SampleHoverMotion(capture, first, fast + frequency * 101 / 1000);
            Check(VisibleOutline() == first, "the outline settles within 101 ms after the last retarget");

            var resized = new Rectangle(first.X, second.Y, first.Width - 40, first.Height);
            setTarget.Invoke(capture, [resized]);
            Present();
            var resizeStart = HoverMotionValue<long>(capture, "Started");
            SampleHoverMotion(capture, resized, resizeStart + frequency * 101 / 2000);
            Check(Math.Abs(VisibleOutline().Top - (first.Top + 0.75 * (resized.Top - first.Top))) <= 1
                && Math.Abs(VisibleOutline().Width - (first.Width + 0.75 * (resized.Width - first.Width))) <= 1,
                "position and size changes share the same easing curve");

            setTarget.Invoke(capture, [second]);
            render.Invoke(capture, [paint]);
            var timer = (CaptureFrameScheduler)type.GetField("_captureFrames", flags)!.GetValue(capture)!;
            Check(timer.Pending, "paint keeps a frame scheduled after retargeting");
            var deadline = Environment.TickCount64 + 1500;
            while ((VisibleOutline() != second || timer.Pending) && Environment.TickCount64 < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
            Check(VisibleOutline() == second && !timer.Pending, "the window paint loop settles at the latest target and stops the timer");
        }

        pointer.SetValue(capture, new Point(62, second.Bottom + 2));
        setTarget.Invoke(capture, [folder]);
        Check((Rectangle)type.GetField("_hoverPreviewTarget", flags)!.GetValue(capture)! == second,
            "a point between rows keeps the current row preview");
        pointer.SetValue(capture, new Point(second.Right + 2, second.Top + 5));
        setTarget.Invoke(capture, [folder]);
        Check((Rectangle)type.GetField("_hoverPreviewTarget", flags)!.GetValue(capture)! == second,
            "a small horizontal gap uses the same parent preview guard");
        pointer.SetValue(capture, new Point(45, second.Bottom + 52));
        setTarget.Invoke(capture, [folder]);
        Check((Rectangle)type.GetField("_hoverPreviewTarget", flags)!.GetValue(capture)! == folder,
            "moving from a row gap into blank space immediately releases an unchanged parent hit");
        pointer.SetValue(capture, new Point(65, 95));
        setTarget.Invoke(capture, [second]);
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        SampleHoverMotion(capture, second, now);
        SampleHoverMotion(capture, second, now + System.Diagnostics.Stopwatch.Frequency);

        var window = new Rectangle(15, 15, 480, 420);
        var step = type.GetField("_targetWheelSteps", flags)!;
        var scroll = type.GetMethod("ApplyTargetWheel", flags)!;
        type.GetField("_cursor", flags)!.SetValue(capture, new Point(65, 95));
        type.GetField("_targetWheelTime", flags)!.SetValue(capture, Environment.TickCount64);
        var candidates = (HashSet<Rectangle>)type.GetField("_targetCandidates", flags)!.GetValue(capture)!;
        foreach (var target in new[] { second, folder, window })
            candidates.Add(new Rectangle(target.X + screen.X, target.Y + screen.Y, target.Width, target.Height));
        foreach (var (direction, target) in new[] { (1, folder), (1, window), (-1, folder), (-1, second) })
        {
            step.SetValue(capture, direction);
            scroll.Invoke(capture, null);
            Check((Rectangle)hover.GetValue(capture)! == target,
                "sequential wheel notches traverse and reverse through slightly clipped ancestors");
        }

        var down = new MouseEventArgs(MouseButtons.Left, 1, 65, 95, 0);
        var jitter = new MouseEventArgs(MouseButtons.Left, 0, 66, 96, 0);
        render.Invoke(capture, [paint]);
        var visible = VisibleOutline();
        var outline = new Point(130, visible.Top - 1);
        var interior = visible.Top + visible.Height / 2;
        Check(frame.GetPixel(120, interior).ToArgb() == Color.White.ToArgb()
            && frame.GetPixel(178, interior).ToArgb() == Color.CornflowerBlue.ToArgb()
            && frame.GetPixel(345, interior).ToArgb() != Color.White.ToArgb(),
            "the hover interior preserves screenshot pixels while its surroundings remain dimmed");
        var beforePress = frame.GetPixel(outline.X, outline.Y);
        var beforeInterior = frame.GetPixel(130, interior);
        mouseDown.Invoke(capture, [down]);
        render.Invoke(capture, [paint]);
        Check(beforePress.ToArgb() == settings.Accent.ToArgb()
            && frame.GetPixel(outline.X, outline.Y).ToArgb() == beforePress.ToArgb()
            && frame.GetPixel(130, interior).ToArgb() == beforeInterior.ToArgb(),
            "the selection outline and mask stay in place across mouse-down");
        Check((Rectangle)selection.GetValue(capture)! == second && !(bool)confirmed.GetValue(capture)!,
            "mouse press retains a pending target without confirming it");
        mouseMove.Invoke(capture, [jitter]);
        Check((Rectangle)selection.GetValue(capture)! == second, "small pointer motion keeps the pending target");
        mouseUp.Invoke(capture, [jitter]);
        Check((Rectangle)selection.GetValue(capture)! == second && (bool)confirmed.GetValue(capture)!,
            "mouse release confirms the latest hovered file after small motion");

        using var drag = new CaptureForm(screen, CaptureMode.Snip, settings);
        drag.Show();
        setTarget.Invoke(drag, [second]);
        mouseDown.Invoke(drag, [down]);
        var logicalThreshold = (int)(4 * drag.DeviceDpi / 96f);
        mouseMove.Invoke(drag, [new MouseEventArgs(MouseButtons.Left, 0, 65 + logicalThreshold, 95, 0)]);
        Check((Rectangle)selection.GetValue(drag)! == second, "motion at the drag threshold retains the pressed target");
        var side = new MouseEventArgs(MouseButtons.Left, 0, 85, 95, 0);
        mouseMove.Invoke(drag, [side]);
        var end = new MouseEventArgs(MouseButtons.Left, 1, 96, 124, 0);
        mouseUp.Invoke(drag, [end]);
        Check((Rectangle)selection.GetValue(drag)! == Rectangle.FromLTRB(65, 95, 96, 124) && (bool)confirmed.GetValue(drag)!,
            "movement past the threshold starts a new rectangle from the original press");
        drag.Close();
        capture.Close();
    }

    private static void CaptureHoverSkipsUndrawnLayers()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using var capture = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            ShowCrosshair = false, AutoMagnifier = false, DetectWindows = false, DetectElements = false
        });
        var type = typeof(CaptureForm);
        var set = type.GetMethod("SetHoverTarget", flags)!;
        var paint = type.GetMethod("OnPaint", flags)!;
        var cursor = type.GetField("_cursor", flags)!;
        var outlineFrame = type.GetField("_hoverOutlineFrame", flags)!;
        var inner = new Rectangle(220, 180, 80, 40);
        var third = new Rectangle(170, 130, 180, 140);
        var second = new Rectangle(100, 70, 320, 260);
        var outer = new Rectangle(30, 20, 500, 400);
        using var image = new Bitmap(560, 450);
        using var graphics = Graphics.FromImage(image);
        using var full = new PaintEventArgs(graphics, new Rectangle(Point.Empty, image.Size));
        using var partial = new PaintEventArgs(graphics, new Rectangle(0, 0, 2, 2));

        void Move(Rectangle target)
        {
            // The pointer is in the newly exposed part of each enclosing layer.
            cursor.SetValue(capture, new Point(target.Left + 2, target.Top + 2));
            set.Invoke(capture, [target]);
        }

        Move(inner);
        SampleHoverMotion(capture, inner, System.Diagnostics.Stopwatch.GetTimestamp());
        paint.Invoke(capture, [full]);
        foreach (var layer in new[] { third, second, outer })
        {
            Move(layer);
            paint.Invoke(capture, [partial]);
            Check(HoverMotionValue<Rectangle>(capture, "Target") == inner
                && Rectangle.Round((RectangleF)outlineFrame.GetValue(capture)!) == inner,
                "a passed layer leaves the displayed animation untouched until a paint can show it");
        }
        SampleHoverMotion(capture, outer, System.Diagnostics.Stopwatch.GetTimestamp());
        paint.Invoke(capture, [full]);
        Check(HoverMotionValue<Rectangle>(capture, "Target") == outer,
            "the next complete paint aims directly at the final layer");
        if (UiTransition.Enabled)
        {
            Check(HoverMotionValue<RectangleF>(capture, "From") == inner,
                "the final layer animation starts at the last displayed rectangle");
            SampleHoverMotion(capture, outer, HoverMotionValue<long>(capture, "Ends"));
            Check(Rectangle.Round((RectangleF)outlineFrame.GetValue(capture)!) == outer,
                "the outline finishes at the outer layer without revisiting the skipped layers");
        }
    }

    private static void CaptureHoverExpandsGraduallyFromElement()
    {
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using var capture = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            ShowCrosshair = false, AutoMagnifier = false, DetectWindows = false, DetectElements = false
        });
        var type = typeof(CaptureForm);
        var set = type.GetMethod("SetHoverTarget", CaptureMembers)!;
        var cursor = type.GetField("_cursor", CaptureMembers)!;
        var frame = type.GetField("_hoverOutlineFrame", CaptureMembers)!;
        var preview = type.GetField("_hoverPreviewTarget", CaptureMembers)!;
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var ticks = System.Diagnostics.Stopwatch.Frequency;
        var first = new Rectangle(60, 70, 330, 37);
        var next = new Rectangle(60, 113, 330, 37);
        var parent = new Rectangle(42, 30, 660, 780);
        cursor.SetValue(capture, new Point(82, first.Top + 18));
        set.Invoke(capture, [first]);
        SampleHoverMotion(capture, first, now);
        cursor.SetValue(capture, new Point(82, next.Top + 18));
        set.Invoke(capture, [next]);
        cursor.SetValue(capture, new Point(82, next.Bottom + 2));
        set.Invoke(capture, [parent]);
        Check((Rectangle)preview.GetValue(capture)! == next, "a brief gap holds the latest child even before its first paint");
        SampleHoverMotion(capture, next, now + ticks / 50);

        var dpi = capture.DeviceDpi / 96f;
        cursor.SetValue(capture, new Point(82, next.Bottom + (int)Math.Ceiling(13 * dpi)));
        type.GetField("_hoverHitResolved", CaptureMembers)!.SetValue(capture, true);
        set.Invoke(capture, [parent]);
        Check((Rectangle)preview.GetValue(capture)! == parent,
            "a resolved parent hit beyond the narrow gap begins expanding without the coarse-hit delay");
        var start = now + ticks / 25;
        SampleHoverMotion(capture, parent, start);
        if (!UiTransition.Enabled) return;

        var firstStep = Rectangle.Round((RectangleF)frame.GetValue(capture)!);
        Check(firstStep.Height > first.Height && firstStep.Height < parent.Height / 4,
            "leaving the brief gap immediately presents a small step toward the parent");
        SampleHoverMotion(capture, parent, start + ticks * 45 / 1000);
        var middleHeight = Rectangle.Round((RectangleF)frame.GetValue(capture)!).Height;
        Check(middleHeight > firstStep.Height && middleHeight < parent.Height,
            "a large expansion still has visible intermediate geometry halfway through");
        SampleHoverMotion(capture, parent, start + ticks * 101 / 1000);
        Check(Rectangle.Round((RectangleF)frame.GetValue(capture)!) == parent,
            "the expansion settles at the current parent within 101 ms");
    }

    private static void CaptureHoverAcrossWindows()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using var capture = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            ShowCrosshair = false, AutoMagnifier = false, DetectWindows = false, DetectElements = false
        });
        var type = typeof(CaptureForm);
        var set = type.GetMethod("SetHoverTarget", flags)!;
        var paint = type.GetMethod("OnPaint", flags)!;
        var native = type.GetField("_nativeTarget", flags)!;
        var preview = type.GetField("_hoverPreviewTarget", flags)!;
        var frame = type.GetField("_hoverOutlineFrame", flags)!;
        var foreground = new Rectangle(100, 140, 180, 100);
        var background = new Rectangle(30, 60, 700, 400);
        using var image = new Bitmap(800, 520);
        using var graphics = Graphics.FromImage(image);
        using var args = new PaintEventArgs(graphics, new Rectangle(Point.Empty, image.Size));

        void Target(IntPtr window, Rectangle bounds)
        {
            native.SetValue(capture, new DesktopTargets.NativeHit(window, window, bounds, bounds));
            set.Invoke(capture, [bounds]);
            SampleHoverMotion(capture, bounds, System.Diagnostics.Stopwatch.GetTimestamp());
            paint.Invoke(capture, [args]);
        }

        Target((IntPtr)1, foreground);
        var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        workArea.Offset(-screen.X, -screen.Y);
        native.SetValue(capture, new DesktopTargets.NativeHit((IntPtr)3, (IntPtr)3, workArea, workArea));
        set.Invoke(capture, [workArea]);
        var gapDeadline = type.GetField("_hoverParentReadyAt", flags)!;
        var deadline = (long)gapDeadline.GetValue(capture)!;
        Check(deadline > 0 && (Rectangle)preview.GetValue(capture)! == foreground,
            "a transient desktop hit between windows holds the last window preview");
        set.Invoke(capture, [workArea]);
        Check((long)gapDeadline.GetValue(capture)! == deadline, "a repeated desktop hit keeps the original deadline");
        Target((IntPtr)2, background);
        Check((Rectangle)preview.GetValue(capture)! == background, "an enclosing window bypasses the same-window parent delay");
        var visible = Rectangle.Round((RectangleF)frame.GetValue(capture)!);
        Check(UiTransition.Enabled ? visible.Width > foreground.Width && visible.Width < background.Width : visible == background,
            "switching windows produces an intermediate frame on the first paint");
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rectangle bounds, int size);

    private static void CaptureNativeTargetSnapshot()
    {
        using var host = new Form { ClientSize = new Size(360, 240), TopMost = true };
        var panel = new Panel { Bounds = new Rectangle(20, 20, 180, 120) };
        var button = new Button { Bounds = new Rectangle(12, 15, 90, 32) };
        panel.Controls.Add(button);
        host.Controls.Add(panel);
        host.Show();
        Application.DoEvents();
        Win32.SetWindowPos(host.Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        var pointer = button.PointToScreen(new Point(8, 8));
        var targets = new DesktopTargets();
        var live = targets.NativeAt(pointer, true);
        Check(live.Window == host.Handle && live.Child == button.Handle,
            $"native detection reaches the nested WinForms control (expected {host.Handle:X}/{button.Handle:X}, got {live.Window:X}/{live.Child:X} at {pointer}. {targets.Describe(pointer)})");
        if (DwmGetWindowAttribute(host.Handle, 9, out var edges, sizeof(int) * 4) == 0)
        {
            var visible = Rectangle.FromLTRB(edges.X, edges.Y, edges.Width, edges.Height);
            if (visible.Width > 0 && visible.Height > 0)
                Check(live.WindowBounds == visible, "automatic window selection aligns to the visible DWM frame");
        }
        Task.Run(() => targets.PrepareChildren(pointer, CancellationToken.None)).GetAwaiter().GetResult();
        button.Left += 55;
        var candidates = new HashSet<Rectangle>();
        var prepared = targets.NativeAt(pointer, true, candidates);
        Check(prepared == live && candidates.Contains(live.Bounds) && candidates.Contains(live.WindowBounds),
            "the capture session uses its prepared native geometry and retains the wheel ancestry");
    }

    private static void CaptureTargetRecognition()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using var capture = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            DetectElements = true, AutoMagnifier = false, ShowCrosshair = false
        });
        var cursor = typeof(CaptureForm).GetField("_cursor", flags)!;
        var currentPoint = typeof(CaptureForm).GetField("_targetCandidatePoint", flags)!;
        var nativeTarget = typeof(CaptureForm).GetField("_nativeTarget", flags)!;
        var selected = typeof(CaptureForm).GetField("_hoverTarget", flags)!;
        var resolve = typeof(CaptureForm).GetMethod("ApplyResolvedTarget", flags)!;
        var coarse = new Rectangle(20, 20, 220, 160);
        var element = new Rectangle(60, 65, 50, 30);
        var sample = new Point(62, 78);
        Rectangle ToScreen(Rectangle bounds) => new(bounds.X + screen.X, bounds.Y + screen.Y, bounds.Width, bounds.Height);
        Point ScreenPoint(Point point) => new(point.X + screen.X, point.Y + screen.Y);
        var hit = new DesktopTargets.NativeHit((IntPtr)1, (IntPtr)2, ToScreen(coarse), ToScreen(coarse));
        nativeTarget.SetValue(capture, hit);

        void Run(Point current, DesktopTargets.NativeHit requestedTarget)
        {
            cursor.SetValue(capture, current);
            currentPoint.SetValue(capture, ScreenPoint(current));
            selected.SetValue(capture, coarse);
            resolve.Invoke(capture, [ScreenPoint(sample), requestedTarget, ToScreen(element), new HashSet<Rectangle> { ToScreen(element) }]);
        }

        Run(new Point(66, 80), hit);
        Check((Rectangle)selected.GetValue(capture)! == element, "slight mouse motion within the same control does not discard recognition");
        Run(new Point(102, 78), hit);
        Check((Rectangle)selected.GetValue(capture)! == element,
            "a result still under the live pointer applies after crossing more than the old motion tolerance");
        var known = typeof(CaptureForm).GetMethod("KnownTargetAt", flags)!;
        Check((Rectangle)known.Invoke(capture, [hit, ScreenPoint(new Point(102, 78))])! == ToScreen(element),
            "returning to a previously resolved element can reuse its bounds without a provider call");
        Check(((Rectangle)known.Invoke(capture, [hit with { Child = (IntPtr)3 }, ScreenPoint(new Point(102, 78))])!).IsEmpty
            && ((Rectangle)known.Invoke(capture, [hit, ScreenPoint(new Point(59, 78))])!).IsEmpty,
            "known bounds never match another native control or the gap outside the element");

        Run(new Point(59, 78), hit);
        Check((Rectangle)selected.GetValue(capture)! == coarse, "recognition does not select a control after the pointer leaves it");
        Run(new Point(66, 80), hit with { Child = (IntPtr)3 });
        Check((Rectangle)selected.GetValue(capture)! == coarse, "late recognition from another native control cannot replace the current target");

        var widerSibling = new Rectangle(60, 100, 95, 30);
        var siblingPoint = new Point(65, 110);
        cursor.SetValue(capture, siblingPoint);
        currentPoint.SetValue(capture, ScreenPoint(siblingPoint));
        selected.SetValue(capture, element);
        resolve.Invoke(capture, [ScreenPoint(siblingPoint), hit, ToScreen(widerSibling), new HashSet<Rectangle> { ToScreen(widerSibling) }]);
        Check((Rectangle)selected.GetValue(capture)! == widerSibling, "recognition can select a wider sibling when the pointer leaves the previous row");
    }

    private static void CaptureAutomationCachesSiblingBounds()
    {
        using var host = new Form { ClientSize = new Size(320, 200), TopMost = true };
        var first = new Button { Text = "One", Bounds = new Rectangle(20, 20, 100, 36) };
        var second = new Button { Text = "Two", Bounds = new Rectangle(20, 66, 100, 36) };
        host.Controls.AddRange([first, second]);
        host.Show();
        Application.DoEvents();

        using var cache = new NativeUiAutomation();
        var a = first.RectangleToScreen(first.ClientRectangle);
        var b = second.RectangleToScreen(second.ClientRectangle);
        var firstPoint = new Point(a.X + 10, a.Y + 10);
        var secondPoint = new Point(b.X + 10, b.Y + 10);
        var window = host.RectangleToScreen(host.ClientRectangle);
        var handle = host.Handle;
        var task = Task.Run(() => cache.Bounds(handle, firstPoint, window, new HashSet<Rectangle>()));
        var deadline = Environment.TickCount64 + 2000;
        while (!task.IsCompleted && Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(1);
        }

        Check(task.IsCompletedSuccessfully && task.Result == a, "a native query resolves the first control");
        var path = new HashSet<Rectangle>();
        Check(cache.CachedBounds(handle, secondPoint, path, out _) == b && path.Contains(b),
            "a sibling can be hit tested from cached geometry without a second provider call");
    }

    private static void MagnifierScreenEdges()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var monitor = Screen.FromPoint(Cursor.Position).Bounds;
        var screen = new Rectangle(monitor.Location, new Size(640, 480));
        using var capture = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            AutoMagnifier = false, DetectWindows = false, DetectElements = false, ShowCrosshair = false, MagnifierHints = true
        });
        var type = typeof(CaptureForm);
        var frozen = (Bitmap)type.GetField("_screenshot", flags)!.GetValue(capture)!;
        var cursor = type.GetField("_cursor", flags)!;
        var draw = type.GetMethod("DrawMagnifier", flags)!;
        var layout = type.GetMethod("MagnifierLayout", flags)!;
        using var rendered = new Bitmap(screen.Width, screen.Height);
        using var graphics = Graphics.FromImage(rendered);
        var background = Color.Magenta;
        var cases = new[]
        {
            (new Point(0, 0), Color.White), (new Point(screen.Width - 1, 0), Color.Black),
            (new Point(0, screen.Height - 1), Color.Gray), (new Point(screen.Width - 1, screen.Height - 1), Color.CornflowerBlue)
        };
        foreach (var (point, sample) in cases)
        {
            graphics.Clear(background);
            frozen.SetPixel(point.X, point.Y, sample);
            cursor.SetValue(capture, point);
            var geometry = (CaptureForm.MagnifierFrame)layout.Invoke(capture, [point])!;
            draw.Invoke(capture, [graphics, geometry]);

            var bounds = new Rectangle(Point.Empty, screen.Size);
            Check(bounds.Contains(geometry.Lens) && bounds.Contains(geometry.Label)
                && !geometry.Lens.Contains(point) && !geometry.Label.Contains(point),
                "magnifier and readout stay on screen and clear the pointer in every corner");
            var redraw = geometry.Bounds;
            Check(redraw.Contains(geometry.Lens) && redraw.Contains(geometry.Label), "magnifier repaint covers the complete lens and readout");
            Check(rendered.GetPixel(geometry.Lens.Left, geometry.Lens.Top).ToArgb() == background.ToArgb(),
                "the lens leaves the screenshot visible through its rounded corner");
            var color = (string)type.GetMethod("ColorValue", flags)!.Invoke(capture, [sample])!;
            Check(rendered.GetPixel(geometry.Cell.X + geometry.Cell.Width / 2, geometry.Cell.Y + geometry.Cell.Height / 2).ToArgb()
                    == sample.ToArgb() && geometry.Info.Contains(color, StringComparison.Ordinal),
                "center pixel and readout preserve the frozen screenshot sample even at a screen corner");
        }
    }

    private static void MagnifierFollowsPointerOverChild()
    {
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using var capture = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            AutoMagnifier = true, ShowCrosshair = false, DetectWindows = false, DetectElements = false,
            ExitCaptureOnDeactivate = false
        });
        var child = new Control { Bounds = new Rectangle(320, 190, 110, 90) };
        capture.Controls.Add(child);
        var cursor = Cursor.Position;
        try
        {
            capture.Show();
            capture.Activate();
            Cursor.Position = new Point(screen.X + 70, screen.Y + 70);
            PumpUntil(() => Bounds() == ExpectedBounds(new Point(70, 70)));
            Check(Bounds() == ExpectedBounds(new Point(70, 70)), "the automatic magnifier appears at its initial sample");

            typeof(CaptureForm).GetField("_recognitionBusy", CaptureMembers)!.SetValue(capture, true);
            var next = new Point(620, 300);
            Cursor.Position = capture.PointToScreen(next);
            PumpUntil(() => Bounds() == ExpectedBounds(next));
            Check(Bounds() == ExpectedBounds(next),
                "the magnifier keeps tracking while the input handler takes the recognition path");

            var childPoint = new Point(340, 210);
            Cursor.Position = child.PointToScreen(new Point(20, 20));
            PumpUntil(() => Bounds() == ExpectedBounds(childPoint));
            Check(Bounds() == ExpectedBounds(childPoint),
                "the magnifier reaches the latest physical cursor even if a child HWND receives the move");
        }
        finally
        {
            capture.Close();
            Cursor.Position = cursor;
        }

        Rectangle Bounds() =>
            (typeof(CaptureForm).GetField("_magnifierFrame", CaptureMembers)!.GetValue(capture) as CaptureForm.MagnifierFrame?)?.Bounds ?? Rectangle.Empty;
        Rectangle ExpectedBounds(Point point) =>
            ((CaptureForm.MagnifierFrame)typeof(CaptureForm).GetMethod("MagnifierLayout", CaptureMembers)!.Invoke(capture, [point])!).Bounds;
        static void PumpUntil(Func<bool> ready)
        {
            var deadline = Environment.TickCount64 + 400;
            while (!ready() && Environment.TickCount64 < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(2);
            }
        }
    }

    private static void CaptureMotionGeometry()
    {
        var desktop = new Size(1600, 1000);
        foreach (var selection in new[] { new Rectangle(600, 700, 320, 240), new Rectangle(20, 20, 1560, 920) })
        {
            var bar = new AnnotationBar();
            bar.Layout(selection, desktop);
            var main = bar.MainBounds;
            bar.Tool = ToolKind.Text;
            bar.Layout(selection, desktop);
            Check(bar.MainBounds == main && !bar.OptionsBounds.IsEmpty,
                $"opening annotation options keeps the main toolbar at its anchor ({selection})");
            bar.Tool = ToolKind.None;
            bar.AttachedPanelHeight = AnnotationBar.SecondaryRowHeight;
            bar.Layout(selection, desktop);
            Check(bar.MainBounds == main && bar.AttachedPanelTop + bar.AttachedPanelHeight <= desktop.Height,
                $"opening translation keeps the main toolbar at its anchor and the translation row on screen ({selection})");
        }

        var sample = Color.FromArgb(99, 110, 123);
        using var image = new Bitmap(60, 60);
        using var graphics = Graphics.FromImage(image);
        graphics.Clear(sample);
        var lens = new Rectangle(10, 10, 40, 40);
        var pixel = new Rectangle(27, 27, 6, 6);
        MagnifierReticle.Draw(graphics, lens, pixel, sample);
        var line = MagnifierReticle.LineColor(sample).ToArgb();
        Check(image.GetPixel(12, pixel.Top).ToArgb() == line && image.GetPixel(12, pixel.Bottom).ToArgb() == line,
            "the two horizontal guides meet the edges of one sample cell");
        Check(image.GetPixel(pixel.Left, 12).ToArgb() == line && image.GetPixel(pixel.Right, 12).ToArgb() == line,
            "the two vertical guides meet the edges of one sample cell");
        Check(image.GetPixel(30, 30).ToArgb() == sample.ToArgb() && image.GetPixel(12, 30).ToArgb() == sample.ToArgb(),
            "the center sample has no additional reticle or center frame");

        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        using var capture = new CaptureForm(screen, CaptureMode.Snip, new AppSettings
        {
            AutoMagnifier = false, DetectWindows = false, DetectElements = false, ShowCrosshair = false,
            CopyAfterCapture = false, MaskOpacity = 0
        });
        capture.Show();
        var update = typeof(CaptureForm).GetMethod("SetHoverTarget", flags)!;
        var outer = new Rectangle(20, 30, 300, 220);
        update.Invoke(capture, [outer]);

        var frozen = (Bitmap)typeof(CaptureForm).GetField("_screenshot", flags)!.GetValue(capture)!;
        using (var background = Graphics.FromImage(frozen))
        {
            background.Clear(Color.Tomato);
            background.FillRectangle(Brushes.CornflowerBlue, 90, 90, 25, 20);
        }
        using (var frame = new Bitmap(140, 140))
        using (var drawing = Graphics.FromImage(frame))
        {
            drawing.Clear(Color.Fuchsia);
            var changed = new Rectangle(85, 85, 30, 30);
            using var paint = new PaintEventArgs(drawing, changed);
            typeof(CaptureForm).GetMethod("OnPaint", flags)!.Invoke(capture, [paint]);
            Check(frame.GetPixel(90, 90).ToArgb() == Color.CornflowerBlue.ToArgb()
                && frame.GetPixel(89, 89).ToArgb() == Color.Tomato.ToArgb()
                && frame.GetPixel(84, 84).ToArgb() == Color.Fuchsia.ToArgb(),
                "a partial capture repaint copies only the corresponding frozen screenshot pixels");
        }

        capture.Close();
    }

    private static void PreferencesMotionLayout()
    {
        using var form = new PreferencesForm(new AppSettings { DisplayLanguage = "zh-CN", InterfaceFontSize = 14 }, PreferencesForm.ControlTab);
        form.Show();
        var navigation = form.Controls.OfType<FluentSettingsLayout.NavigationButton>().ToArray();
        Check(navigation.Length == 9 && navigation.All(item => item.TabStop && item.CanFocus),
            "every preferences category has a keyboard-focusable navigation item");
        form.Width = form.MinimumSize.Width;
        var page = form.Controls.OfType<Panel>().Single(panel => panel.AutoScroll);
        var rows = page.Controls.OfType<FluentSettingRow>().ToArray();
        Check(rows.Length > 4 && rows.All(row => row.Right <= page.ClientSize.Width && row.Controls.Cast<Control>()
            .Where(child => child.Visible).All(child => child.Right <= row.ClientSize.Width && child.Bottom <= row.ClientSize.Height)),
            "the settings rows fit a narrow window with a larger font");
        page.AutoScrollPosition = new Point(0, 180);
        var position = page.AutoScrollPosition;
        form.SelectTab(0);
        form.SelectTab(PreferencesForm.ControlTab);
        Check(position.Y < 0 && page.AutoScrollPosition == position, "returning to a category restores its scroll position");
        Check(page.Controls.OfType<FluentSettingRow>().SelectMany(row => row.Controls.OfType<HotkeyKeycaps>())
            .Any(caps => caps.AccessibleName == "F1"), "the shortcut list uses accessible, shared keycaps");
        var change = page.Controls.OfType<FluentSettingRow>().SelectMany(row => row.Controls.OfType<FluentButton>()).First();
        Check(change.Focus(), "a shortcut editor button can receive keyboard focus");
        form.SelectSubPage(0, 0);
        form.SelectSubPage(PreferencesForm.ControlTab, 0);
        var restored = page.Controls.OfType<FluentSettingRow>().SelectMany(row => row.Controls.OfType<FluentButton>()).First();
        Check(restored.Focused, "switching away from page content and back restores the previously focused control");
    }

    private static void TranslationLanguageScrolling()
    {
        using var form = new Form { ClientSize = new Size(700, 100) };
        using var panel = new TranslationPanel(1, "en", "zh-CN");
        ContextMenuStrip? popup = null;
        panel.MenuOpening += menu => popup = menu;
        form.Controls.Add(panel);
        form.Show();
        panel.ShowLanguages(true);
        Application.DoEvents();

        var list = popup?.Items.OfType<ToolStripControlHost>().Select(host => host.Control).OfType<ListBox>().SingleOrDefault();
        Check(list is { ScrollAlwaysVisible: true } && list.Items.Count * list.ItemHeight > list.Height,
            "a long language list shows a vertical scrollbar");
        Check(list!.Items.Cast<string>().Any(option => option.Contains("日本語", StringComparison.Ordinal)),
            "translation language options include their native names");
        var widestOption = list.Items.Cast<string>().Max(option => TextRenderer.MeasureText(option, list.Font,
            new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width);
        var rowInsets = (int)Math.Round(26 * panel.DeviceDpi / 96f) + (int)Math.Round(5 * panel.DeviceDpi / 96f);
        Check(list.GetItemRectangle(list.TopIndex).Width >= widestOption + rowInsets,
            "the shared dropdown fits the longest localized option beside the scrollbar");
        var top = list!.TopIndex;
        SendLanguageListMessage(list.Handle, 0x020A, new IntPtr(-120 << 16), IntPtr.Zero);
        Check(list.TopIndex > top && panel.SourceLanguage == "en", "wheel scroll leaves the current language selected");
        SendLanguageListMessage(list.Handle, 0x0100, (IntPtr)Keys.End, IntPtr.Zero);
        CloseChooser(list, Keys.Enter);
        Check(!popup!.Visible && panel.SourceLanguage == TranslationLanguages.All[^1].Code,
            "the last language remains reachable and Enter commits it");

        panel.ShowLanguages(false);
        Application.DoEvents();
        var target = (ListBox)((ToolStripControlHost)popup!.Items[0]).Control;
        CloseChooser(target, Keys.Escape);
        Check(!popup.Visible && panel.TargetLanguage == "zh-CN", "Escape keeps the selected target language");
    }

    private static void CancelledTranslatorSelection()
    {
        if (MicrosoftTranslatorCredentials.HasKey())
        {
            Console.WriteLine("SKIP: cancellation regression requires Microsoft Translator to be unconfigured.");
            return;
        }

        var settings = new AppSettings { DisplayLanguage = "zh-CN" };
        using var form = new PreferencesForm(settings);
        form.Show();
        var field = form.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<FluentSettingRow>())
            .SelectMany(row => row.Controls.OfType<FluentButton>())
            .Single(button => button.AccessibleName == "翻译服务" && button.DropDown);
        field.PerformClick();
        Application.DoEvents();
        var choices = (ListBox)Control.FromHandle(GetFocus())!;
        var previous = choices.SelectedIndex;
        var previousLabel = field.Text;
        SendLanguageListMessage(choices.Handle, 0x0100, (IntPtr)Keys.End, IntPtr.Zero);
        Check(TranslationProviders.Choices[choices.SelectedIndex].Kind == TranslationProviderKind.Microsoft,
            "keyboard navigation highlights Microsoft Azure before confirmation");
        var cancelled = false;
        using var cancel = new System.Windows.Forms.Timer { Interval = 25 };
        cancel.Tick += (_, _) =>
        {
            foreach (var dialog in Application.OpenForms.Cast<Form>().Where(open => open.Modal).ToArray())
            {
                cancelled = true;
                dialog.DialogResult = DialogResult.Cancel;
            }
        };
        cancel.Start();
        CloseChooser(choices, Keys.Enter);
        cancel.Stop();
        field.PerformClick();
        Application.DoEvents();
        choices = (ListBox)Control.FromHandle(GetFocus())!;
        Check(cancelled && settings.TranslationProvider == TranslationProviderKind.Bing
            && choices.SelectedIndex == previous && field.Text == previousLabel,
            "canceling Microsoft credentials keeps the displayed and saved provider in sync");
    }

    private static void PreferencesChooserSelection()
    {
        using var form = new Form { ClientSize = new Size(420, 140) };
        var options = Enumerable.Range(1, 24).Select(number => $"Option {number}").ToArray();
        var committed = -1;
        using var button = FluentChooser.Create(options, 12, index => committed = index);
        button.Bounds = new Rectangle(12, 12, 190, 32);
        form.Controls.Add(button);
        form.Show();
        button.Focus();
        button.PerformClick();
        Application.DoEvents();

        var list = Control.FromHandle(GetFocus()) as ListBox;
        Check(list is { SelectedIndex: 12, ScrollAlwaysVisible: true } && list.TopIndex > 0,
            "the preferences picker focuses and scrolls to the saved choice on open");
        var popup = (ContextMenuStrip)list!.Parent!;
        var labelWidth = TextRenderer.MeasureText(options[^1], list.Font,
            new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
        var reserved = (int)Math.Round(31 * button.DeviceDpi / 96f);
        Check(popup.Width >= button.Width && list.GetItemRectangle(12).Width >= labelWidth + reserved,
            $"the popup fits its field and full option text ({popup.Width}px popup, {button.Width}px field, {list.GetItemRectangle(12).Width}px row, {labelWidth}px text)");
        SendLanguageListMessage(list!.Handle, 0x0100, (IntPtr)Keys.End, IntPtr.Zero);
        Check(list.SelectedIndex == 23 && committed == -1 && button.Text == "Option 13",
            "keyboard navigation previews the last choice before confirmation");
        CloseChooser(list, Keys.Escape);
        Application.DoEvents();
        Check(button.Focused && committed == -1 && button.Text == "Option 13",
            "Escape restores focus and keeps the saved choice");

        button.PerformClick();
        Application.DoEvents();
        list = (ListBox)Control.FromHandle(GetFocus())!;
        SendLanguageListMessage(list.Handle, 0x0100, (IntPtr)Keys.End, IntPtr.Zero);
        CloseChooser(list, Keys.Enter);
        Application.DoEvents();
        Check(button.Focused && committed == 23 && button.Text == "Option 24",
            "Enter commits the previewed choice and returns focus to the chooser");
    }

    private static void AnnotationChooserSelection()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        var preset = new Rectangle(screen.Left + 80, screen.Top + 60, 360, 180);
        var settings = new AppSettings { DetectWindows = false, DetectElements = false, ShowCrosshair = false };
        using var capture = new CaptureForm(screen, CaptureMode.Snip, settings, preset);
        var command = typeof(CaptureForm).GetMethod("Command", flags)!;
        var bar = (AnnotationBar)typeof(CaptureForm).GetField("_bar", flags)!.GetValue(capture)!;
        capture.Show();
        command.Invoke(capture, ["text"]);
        bar.FontSize = 17.5f;
        Application.DoEvents();
        command.Invoke(capture, ["fontsize"]);
        Application.DoEvents();

        var sizes = (ListBox)Control.FromHandle(GetFocus())!;
        var popup = (ContextMenuStrip)sizes.Parent!;
        var header = popup.Items.OfType<ToolStripControlHost>().Select(host => host.Control).OfType<FluentInputFrame>().Single();
        Check(sizes.SelectedItem?.ToString() == $"{17.5:0.#} pt" && sizes.Top >= header.Bottom && popup.ClientRectangle.Contains(sizes.Bounds),
            "the font size popup shows the numeric field and preselects the current custom size without clipping the list");
        SendLanguageListMessage(sizes.Handle, 0x0100, (IntPtr)Keys.End, IntPtr.Zero);
        CloseChooser(sizes, Keys.Enter);
        Check(bar.FontSize == 72f, "the capture toolbar applies the confirmed font size");
        Application.DoEvents();

        command.Invoke(capture, ["arrow"]);
        bar.ArrowStyle = ArrowStyle.Open;
        Application.DoEvents();
        command.Invoke(capture, ["arrowstyle"]);
        Application.DoEvents();
        var arrows = (ListBox)Control.FromHandle(GetFocus())!;
        Check(arrows.SelectedIndex == 2, "the arrow picker preselects the active shape");
        SendLanguageListMessage(arrows.Handle, 0x0100, (IntPtr)Keys.End, IntPtr.Zero);
        CloseChooser(arrows, Keys.Enter);
        Check(bar.ArrowStyle == ArrowStyle.TaperedOutline, "the capture toolbar applies the confirmed arrow style");
        Application.DoEvents();
    }

    private static void CloseChooser(ListBox list, Keys key)
    {
        var popup = (ContextMenuStrip)list.Parent!;
        SendLanguageListMessage(list.Handle, 0x0100, (IntPtr)key, IntPtr.Zero);
        var deadline = Environment.TickCount64 + 1500;
        while (popup.Visible && Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
        if (popup.Visible) throw new InvalidOperationException("The chooser did not close.");
        Application.DoEvents();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendLanguageListMessage(IntPtr window, uint message, IntPtr wordParam, IntPtr longParam);

    private static void TranslationPanelCorners()
    {
        foreach (var (dark, highContrast) in new[] { (false, false), (true, false), (false, true) })
        foreach (var scale in new[] { 1f, 1.5f })
        {
            using var theme = AppTheme.Override(dark, highContrast: highContrast);
            var backdrop = Color.FromArgb(91, 120, 156);
            using var host = new Form { BackColor = Color.Black };
            host.Paint += (_, e) => e.Graphics.Clear(backdrop);
            using var panel = new TranslationPanel(scale, "en", "zh-CN") { Location = new Point(12, 12) };
            host.ClientSize = new Size(panel.Width + 24, panel.Height + 24);
            host.Controls.Add(panel);

            foreach (var width in new[] { panel.Width, panel.Width - 72 })
            {
                panel.Width = width;
                using var image = new Bitmap(panel.Width, panel.Height);
                panel.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                var corners = new[] { Point.Empty, new Point(image.Width - 1, 0),
                    new Point(0, image.Height - 1), new Point(image.Width - 1, image.Height - 1) };
                Check(corners.All(p => image.GetPixel(p.X, p.Y).ToArgb() == backdrop.ToArgb()),
                    $"the screenshot shows through all translation panel corners (dark={dark}, scale={scale}, width={width})");
                Check(image.GetPixel(image.Width / 2, image.Height - 3).ToArgb() == AppTheme.Current.Card.ToArgb(),
                    "the translation panel still fills its interior with the toolbar surface color");
                panel.SetResult(new TranslationResult("Translated", "en"));
                foreach (var action in panel.Controls.OfType<Button>()
                    .Where(button => button.Tag is "重新翻译" or "复制识别文字"))
                {
                    typeof(Control).GetMethod("OnMouseEnter", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                        .Invoke(action, [EventArgs.Empty]);
                    using var hover = new Bitmap(action.Width, action.Height);
                    action.DrawToBitmap(hover, action.ClientRectangle);
                    Check(hover.GetPixel(0, 0).ToArgb() == AppTheme.Current.Card.ToArgb()
                        && hover.GetPixel(action.Width - 1, action.Height - 1).ToArgb() == AppTheme.Current.Card.ToArgb(),
                        $"translation action hover corners match the toolbar (dark={dark}, scale={scale}, action={action.Tag})");
                    Check(Enumerable.Range(0, hover.Width).Any(x =>
                        hover.GetPixel(x, hover.Height / 2).ToArgb() == AppTheme.Current.Hover.ToArgb()),
                        $"the translation action retains hover feedback (dark={dark}, scale={scale}, action={action.Tag})");
                }
                foreach (var chooser in panel.Controls.OfType<FluentButton>())
                {
                    // Exercise the button's own paint buffer, which is composited separately on screen.
                    using var field = new Bitmap(chooser.Width, chooser.Height);
                    using var graphics = Graphics.FromImage(field);
                    graphics.Clear(Color.Black);
                    using var paint = new PaintEventArgs(graphics, chooser.ClientRectangle);
                    typeof(FluentButton).GetMethod("OnPaint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                        .Invoke(chooser, [paint]);
                    var card = AppTheme.Current.Card.ToArgb();
                    Check(field.GetPixel(0, 0).ToArgb() == card &&
                        field.GetPixel(field.Width - 1, 0).ToArgb() == card &&
                        field.GetPixel(0, field.Height - 1).ToArgb() == card &&
                        field.GetPixel(field.Width - 1, field.Height - 1).ToArgb() == card,
                        $"the translation chooser paints opaque toolbar-colored corners (dark={dark}, scale={scale})");
                }
            }
        }
    }

    private static void RecognitionCardCorners()
    {
        foreach (var dark in new[] { false, true })
        {
            using var theme = AppTheme.Override(dark);
            using var form = new RecognitionResultForm("https://example.test");
            var text = Descendants(form).OfType<TextBox>().Single();
            var card = text.Parent!;
            using var image = new Bitmap(card.Width, card.Height);
            card.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
            Check(image.GetPixel(0, 0).ToArgb() == form.BackColor.ToArgb() &&
                image.GetPixel(image.Width - 1, image.Height - 1).ToArgb() == form.BackColor.ToArgb(),
                $"recognition card corners show the window background (dark={dark})");
            Check(image.GetPixel(image.Width / 2, image.Height - 4).ToArgb() == AppTheme.Current.Card.ToArgb(),
                "the recognition card keeps its surface color");
            Check(text.ReadOnly && text.Text == "https://example.test" && text.BackColor.ToArgb() == AppTheme.Current.Card.ToArgb(),
                "the recognition result remains selectable and visually integrated into the card");
        }
    }

    private static void PinDesktopChecks()
    {
        const System.Reflection.BindingFlags instancePrivate =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var settings = new AppSettings { PinShadow = false, ActivateNewPin = false };
        var primary = Screen.PrimaryScreen!;
        var area = primary.WorkingArea;
        var screenBounds = primary.Bounds;
        var center = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);

        using (var pin = new PinForm(new Bitmap(80, 72), center, settings: settings))
        {
            var style = GetPinWindowStyle(pin.Handle, -20).ToInt64();
            Check((style & 0x80) != 0 && (style & 0x40000) == 0, "pin HWND is excluded from the Windows task switcher");
            Check((style & 0x08000000) == 0, "pin can still activate for keyboard commands");

            var pinType = typeof(PinForm);
            pinType.GetField("_grab", instancePrivate)!.SetValue(pin, pin.Location);
            var move = pinType.GetMethod("MovePin", instancePrivate)!;
            move.Invoke(pin, [new Point(screenBounds.Right - 1, screenBounds.Bottom - 1)]);
            Check(pin.Right > screenBounds.Right && pin.Bottom > screenBounds.Bottom,
                $"pin can be dragged past the bottom-right screen edge: {pin.Bounds}");
            Check(Rectangle.Intersect(pin.Bounds, screenBounds).Size == new Size(32, 32),
                "dragging into the bottom-right corner keeps a 32-pixel grip on each axis");
            move.Invoke(pin, [center]);
            Check(screenBounds.Contains(pin.Bounds), "the pin can be dragged back onto the screen");

            pinType.GetField("_grab", instancePrivate)!.SetValue(pin, new Point(pin.Right - 1, pin.Bottom - 1));
            move.Invoke(pin, [screenBounds.Location]);
            Check(pin.Left < screenBounds.Left && pin.Top < screenBounds.Top &&
                Rectangle.Intersect(pin.Bounds, screenBounds).Size == new Size(32, 32),
                "the top-left corner also allows partial off-screen placement");
        }

        foreach (var screen in Screen.AllScreens)
        {
            var workArea = screen.WorkingArea;
            var edge = new Point(workArea.Right - 1, workArea.Bottom - 1);
            using var pin = new PinForm(new Bitmap(workArea.Width + 80, 192), edge, settings: settings);
            _ = pin.Handle;
            Check(workArea.Contains(pin.Bounds), $"oversized pin is fully visible on {screen.DeviceName}: {pin.Bounds}");
            Check(pin.Image.Width == workArea.Width + 80, "fitting keeps the original bitmap");
            Check(Math.Abs(pin.Height - (double)pin.Width * pin.Image.Height / pin.Image.Width) <= 1,
                "fitting preserves the image aspect ratio");
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetPinWindowStyle(nint window, int index);

    private static void TextCaret()
    {
        foreach (var (scale, width, edge) in new[] { (1f, 2, 1), (1.5f, 3, 2), (2f, 4, 2) })
        {
            using var bitmap = new Bitmap(32, 28);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.Clear(Color.Black);
            var center = new Rectangle(16, 4, 1, 20);
            TextEditLayout.DrawCaret(graphics, center, Color.DodgerBlue, scale);
            var left = center.X - width / 2;
            var bands = Enumerable.Range(0, bitmap.Width).Select(x =>
                x >= left && x < left + width ? Color.DodgerBlue.ToArgb()
                : x >= left - edge && x < left + width + edge ? Color.White.ToArgb()
                : Color.Black.ToArgb()).ToArray();
            Check(Enumerable.Range(center.Top, center.Height).All(y =>
                bands.Select((color, x) => bitmap.GetPixel(x, y).ToArgb() == color).All(matches => matches)),
                $"text caret is a straight {width}-pixel stem at {scale:P0} scaling");
        }
    }

    private static void TextAnnotationResize()
    {
        using var image = new Bitmap(360, 200);
        using var graphics = Graphics.FromImage(image);
        var text = new TextShape { At = new Point(20, 20), Text = "Resize\r\ntext", Color = Color.White };
        var original = (TextShape)text.Clone();
        var bounds = text.Bounds(graphics);
        var wide = new RectangleF(bounds.X, bounds.Y, bounds.Width * 2, bounds.Height);
        AnnotationGeometry.Transform(text, original, bounds, wide);
        var stretched = text.Bounds(graphics);
        Check(Math.Abs(stretched.Width - wide.Width) < 1 && Math.Abs(stretched.Height - bounds.Height) < 1,
            "widening text scales only its horizontal axis");

        graphics.Clear(Color.Black);
        text.Render(graphics, image);
        var beyondOriginalWidth = Enumerable.Range((int)Math.Ceiling(bounds.Right), (int)bounds.Width / 2)
            .Any(x => Enumerable.Range(text.At.Y, (int)Math.Ceiling(bounds.Height)).Any(y => image.GetPixel(x, y).R > 128));
        Check(beyondOriginalWidth, "the exported glyphs stretch with the selection frame");

        var shortAndWide = new RectangleF(wide.X, wide.Y + wide.Height / 2, wide.Width, wide.Height / 2);
        AnnotationGeometry.Transform(text, (TextShape)text.Clone(), stretched, shortAndWide);
        var shortened = text.Bounds(graphics);
        Check(Math.Abs(shortened.Width - wide.Width) < 1 && Math.Abs(shortened.Bottom - wide.Bottom) < 1
            && Math.Abs(shortened.Height - wide.Height / 2) < 1,
            "dragging the top edge changes height and keeps the opposite edge fixed");
    }

    private static void TextAnnotationHandles()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        var preset = new Rectangle(screen.Left + 70, screen.Top + 55, 480, 300);
        var settings = new AppSettings { DetectWindows = false, DetectElements = false, ShowCrosshair = false };
        using var capture = new CaptureForm(screen, CaptureMode.Snip, settings, preset);
        object? Call(string name, params object[] args) => typeof(CaptureForm).GetMethod(name, flags)!.Invoke(capture, args);
        T Field<T>(string name) => (T)typeof(CaptureForm).GetField(name, flags)!.GetValue(capture)!;
        void Mouse(string name, Point position) => Call(name, new MouseEventArgs(MouseButtons.Left, 1, position.X, position.Y, 0));
        capture.Show();
        Application.DoEvents();
        Call("Command", "text");
        capture.Update();
        var start = new Point(165, 150);
        Mouse("OnMouseDown", start);
        Mouse("OnMouseUp", start);
        var editor = Field<TextBox?>("_ime");
        Check(editor is not null, "clicking inside the capture region starts text editing");
        editor!.Text = "Resize me\r\nsecond line";
        using var graphics = capture.CreateGraphics();
        var initial = TextEditLayout.Bounds(graphics, Field<Font>("_textFont"), editor.Text, start, new SizeF(1, 1));

        Point Handle(RectangleF text, bool rightEdge)
        {
            var offset = (int)Math.Round(8 * capture.DeviceDpi / 96f);
            return rightEdge ? Point.Round(new PointF(text.Right + offset, text.Top + text.Height / 2))
                : Point.Round(new PointF(text.Left + text.Width / 2, text.Bottom + offset));
        }

        var right = Handle(initial, rightEdge: true);
        Mouse("OnMouseDown", right);
        var wider = new Point(right.X + 44, right.Y);
        Mouse("OnMouseMove", wider);
        Mouse("OnMouseUp", wider);
        var text = Field<TextShape>("_activeText");
        var wideBounds = text.Bounds(graphics);
        Check(Math.Abs(wideBounds.Width - initial.Width - 44) < 1 && Math.Abs(wideBounds.Height - initial.Height) < 1,
            "the right handle remains usable while typing and only widens the text");

        var bottom = Handle(wideBounds, rightEdge: false);
        var taller = new Point(bottom.X, bottom.Y + 28);
        Mouse("OnMouseDown", bottom);
        Mouse("OnMouseMove", taller);
        Mouse("OnMouseUp", taller);
        var tallBounds = text.Bounds(graphics);
        Check(Math.Abs(tallBounds.Height - wideBounds.Height - 28) < 1 && Math.Abs(tallBounds.Width - wideBounds.Width) < 1,
            "the bottom handle only stretches the text vertically");

        right = Handle(tallBounds, rightEdge: true);
        Mouse("OnMouseDown", right);
        Call("DragAnnotation", new Point(right.X - 20, right.Y), true);
        var scaled = text.Bounds(graphics);
        Check(scaled.Width < tallBounds.Width && scaled.Height < tallBounds.Height &&
            Math.Abs(scaled.Width / scaled.Height - tallBounds.Width / tallBounds.Height) < .01f,
            "Shift and a side handle shrink both axes in the current ratio");
        Call("FinishAnnotationDrag", true);
        text = Field<TextShape>("_activeText");
        Check(text.Bounds(graphics) == tallBounds, "canceling a resize restores both axes");

        var secondLine = new Point(start.X + 4, (int)(tallBounds.Top + tallBounds.Height * .75f));
        Mouse("OnMouseDown", secondLine);
        Mouse("OnMouseUp", secondLine);
        Check(Field<TextBox>("_ime").SelectionStart >= "Resize me\r\n".Length,
            "clicking stretched text still places the caret on the intended line");
        Call("CommitText");
        Call("Undo");
        Check(Field<List<Shape>>("_shapes").OfType<TextShape>().Single().Bounds(graphics) == wideBounds,
            "undo restores the dimensions before the last committed resize");
    }

    private static void AlignmentDiagnostics()
    {
        static FrameAlignment Analyze(int width, int height, int offset, int brightness, int contentRows = int.MaxValue)
        {
            const int block = 16;
            var random = new Random(0);
            var anchors = new int[(height + offset) / block + 2, FrameSample.Columns];
            for (var y = 0; y < anchors.GetLength(0); y++)
            for (var x = 0; x < FrameSample.Columns; x++)
                anchors[y, x] = random.Next(65, 151);

            FrameSample Sample(int start, int adjustment)
            {
                var gray = new byte[height * FrameSample.Columns];
                for (var y = 0; y < height; y++)
                for (var x = 0; x < FrameSample.Columns; x++)
                {
                    var row = Math.Min(y + start, contentRows);
                    var fraction = (row % block) / (double)block;
                    gray[y * FrameSample.Columns + x] =
                        (byte)(anchors[row / block, x] * (1 - fraction) + anchors[row / block + 1, x] * fraction + adjustment);
                }
                return new FrameSample(width, height, gray);
            }

            return FrameMatcher.Analyze(Sample(0, 0), Sample(offset, brightness));
        }

        const int height = 720, offset = 300, width = 1503;
        var normal = Analyze(width, height, offset, 0);
        Check(normal.Match == new FrameMatch(MatchKind.Forward, offset), "known displacement accepted");
        foreach (var (w, h, shift) in new[] { (width, height, offset), (1963, 541, 150) })
        {
            var recovered = Analyze(w, h, shift, 3);
            Check(recovered.Match == new FrameMatch(MatchKind.Forward, shift) &&
                recovered.Search.Rival is { Offset: var rival } && Math.Abs(rival - shift) == 3 &&
                recovered.Search.Verification is 3,
                $"nearby candidate verified at the exact offset after a brightness change: {w}x{h}, {recovered}");
        }
        var insufficient = Analyze(width, height, offset, 3, offset + (height - offset) / 3);
        Check(insufficient.Match.Kind == MatchKind.Uncertain && insufficient.Search.Status == AlignmentStatus.NearbyUnverified,
            $"a single band cannot establish a precise offset: {insufficient}");
        Check(FrameMatcher.MinimumOverlap(height) == 144, "diagnostic overlap limit is the matcher's limit");

        using var outline = new CaptureOutline(new Rectangle(100, 100, width, height), Color.Blue);
        const int joinRow = height - offset + 3;
        Check(outline.Region is { } rim && !rim.IsVisible(100, joinRow) && rim.IsVisible(1, joinRow),
            "the capture outline leaves the entire selected content visible");
    }

    private static void SparseOverlapMatching()
    {
        const int width = 2067, height = 631, displacement = 300, rowHeight = 184;
        const int columns = FrameSample.Columns;
        static FrameSample LimitedDetail(int h)
        {
            var gray = new byte[h * FrameSample.Columns];
            foreach (var row in new[] { 12, 21 })
            foreach (var column in new[] { 8, 12 })
                gray[row * FrameSample.Columns + column] = 100;
            return new FrameSample(500, h, gray);
        }
        var small = LimitedDetail(55);
        var tall = LimitedDetail(400);
        Check(FrameMatcher.HasOverlapDetail(small, small, 0) && !FrameMatcher.HasOverlapDetail(tall, tall, 0),
            "same retained edges are evaluated relative to the overlap area");
        var blank = new FrameSample(500, height, new byte[height * columns]);
        Check(FrameMatcher.IsVisuallyUnchanged(blank, blank) && FrameMatcher.Analyze(blank, blank).Search.Status == AlignmentStatus.LowTexture,
            "stable blank frames provide no evidence of the end of scrolling");
        foreach (var repeating in new[] { false, true })
        {
            var document = new byte[(height + displacement) * columns];
            Array.Fill(document, (byte)245);
            var random = new Random(651);
            var pattern = new int[6, 12];
            for (var top = 0; top < height + displacement; top += rowHeight)
            {
                if (top == 0 || !repeating)
                    for (var line = 0; line < pattern.GetLength(0); line++)
                    for (var x = 0; x < pattern.GetLength(1); x++)
                        pattern[line, x] = random.Next(-3, 4);
                for (var line = 0; line < pattern.GetLength(0); line++)
                for (var x = 0; x < pattern.GetLength(1); x++)
                {
                    var y = top + 18 + line * 24 + pattern[line, x];
                    if (y + 2 >= height + displacement) continue;
                    document[y * columns + x + 7] = 135;
                    document[(y + 1) * columns + x + 7] = 135;
                }
            }

            var first = new FrameSample(width, height, document[..(height * columns)]);
            var next = new FrameSample(width, height, document[(displacement * columns)..].Select(value => (byte)(value + 3)).ToArray());
            var result = FrameMatcher.Analyze(first, next);
            if (repeating)
                Check(result.Match.Kind == MatchKind.Uncertain, $"identical repeated edges cannot break an offset tie: {result}");
            else
                Check(result.Match == new FrameMatch(MatchKind.Forward, displacement) &&
                    result.Search.Rival is { Offset: var rival } && Math.Abs(rival - displacement) > 100 && result.Search.EdgeAgreement > .70,
                    $"sparse text edges distinguish the real offset from a similarly laid out row: {result}");
        }
    }

    private static void DistantRivalAfterNearbyVerification()
    {
        const int width = 1575, height = 632, displacement = 300, itemHeight = 183;
        const int columns = FrameSample.Columns;
        var document = new byte[(height + displacement) * columns];
        for (var y = 0; y < height + displacement; y++)
        for (var x = 0; x < columns; x++)
        {
            var value = 235;
            if (x % 3 == 0 && x >= 5 && x < 43)
                value -= y * 12 / itemHeight + (int)(4 * Math.Sin((y + 2 * x) / 9.0));
            if (y % itemHeight == 22 && x >= 5 && x < 44 && x % 3 != 0)
                value -= 25;
            document[y * columns + x] = (byte)value;
        }

        // Each item has similarly placed text, with small differences in its
        // exact edges. The smooth columns give the coarse search a nearby rival.
        var random = new Random(2);
        for (var top = 0; top < height + displacement; top += itemHeight)
        for (var line = 0; line < 4; line++)
        for (var x = 6; x < 38; x += 2)
        {
            if (x % 3 == 0) continue;
            var y = top + 35 + line * 23 + random.Next(-6, 7);
            if (y + 2 >= height + displacement) continue;
            document[y * columns + x] = 130;
            document[(y + 1) * columns + x] = 130;
        }

        var first = new FrameSample(width, height, document[..(height * columns)]);
        var next = new FrameSample(width, height, document[(displacement * columns)..].Select(value => (byte)(value + 2)).ToArray());
        var result = FrameMatcher.Analyze(first, next);
        Check(result.Match == new FrameMatch(MatchKind.Forward, displacement) &&
            result.Search.Rival is { Offset: 231 } && result.Search.Verification is 2 && result.Search.EdgeAgreement is 1,
            $"a distant rival found after nearby verification gets checked against the sparse content edges: {result}");
    }

    private static void ToolbarIcons()
    {
        const string scrollId = BundledScrollPlugin.CaptureCommand;
        using var source = new Bitmap(24, 24);
        using (var graphics = Graphics.FromImage(source)) graphics.Clear(Color.MediumPurple);
        foreach (var dark in new[] { false, true })
        {
            using var palette = AppTheme.Override(dark);
            var bar = new AnnotationBar
            {
                PluginButtons = [(scrollId, "Scrolling screenshot", source), ("test/plugin", "Custom", source)]
            };
            var screen = new Size(900, 540);
            bar.Layout(new Rectangle(50, 50, 300, 250), screen);
            using var image = new Bitmap(screen.Width, screen.Height);
            using (var graphics = Graphics.FromImage(image)) bar.Render(graphics);
            bool HasColor(string id, Color color)
            {
                var bounds = bar.ItemBounds(id);
                return Enumerable.Range(bounds.Left, bounds.Width).Any(x =>
                    Enumerable.Range(bounds.Top, bounds.Height).Any(y => image.GetPixel(x, y).ToArgb() == color.ToArgb()));
            }
            Check(HasColor(scrollId, Color.MediumPurple),
                "the scrolling command uses its original plugin artwork");
            Check(HasColor("test/plugin", Color.MediumPurple), "third-party plugin artwork retains its original color");
        }

        foreach (var dimension in new[] { 16, 20, 24 })
        {
            using var icon = AppIcon.Load(dimension);
            using var bitmap = icon.ToBitmap();
            Check(bitmap.Size == new Size(dimension, dimension), $"Windows loads the {dimension}px icon frame");
            Check(bitmap.GetPixel(dimension / 2, dimension / 2).G > bitmap.GetPixel(dimension / 2, dimension / 2).B,
                $"the green diagonal remains present at {dimension}px");
        }
    }

    private static void IconAssets()
    {
        var directory = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "icon-checks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            Check(PluginIcon.Load(directory, "") is null, "legacy plugins need no icon asset");
            using (var source = new Bitmap(48, 24))
            {
                using var g = Graphics.FromImage(source); g.Clear(Color.MediumPurple);
                source.Save(Path.Combine(directory, "custom.png"), ImageFormat.Png);
            }
            using var icon = PluginIcon.Load(directory, "custom.png")!;
            using (var exclusive = new FileStream(Path.Combine(directory, "custom.png"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Check(icon.GetPixel(10, 10).ToArgb() == Color.MediumPurple.ToArgb(), "plugin PNG decoded independently of file lifetime");
            using var rendered = new Bitmap(40, 40);
            using (var graphics = Graphics.FromImage(rendered)) PluginIcon.Draw(graphics, icon, new Rectangle(0, 0, 40, 40), Color.Black);
            Check(rendered.GetPixel(20, 20).ToArgb() == Color.MediumPurple.ToArgb() && rendered.GetPixel(20, 2).A == 0, "arbitrary plugin artwork retains color and aspect ratio");
            foreach (var path in new[] { "../custom.png", "assets/../../custom.png", "C:/custom.png", "\\\\server\\custom.png", "custom.svg" })
            {
                try { PluginIcon.Load(directory, path); throw new Exception("Invalid icon path accepted: " + path); }
                catch (InvalidDataException) { _checks++; }
            }
            File.WriteAllText(Path.Combine(directory, "broken.png"), "not an image");
            try { using var broken = PluginIcon.Load(directory, "broken.png"); throw new Exception("Invalid PNG accepted."); }
            catch (ArgumentException) { _checks++; }
        }
        finally { Directory.Delete(directory, true); }
    }

    private static void Algorithms()
    {
        using var source = new Bitmap(160, 700, PixelFormat.Format32bppArgb);
        var random = new Random(1234);
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++) source.SetPixel(x, y, Color.FromArgb(random.Next(256), random.Next(256), random.Next(256)));
        using var first = source.Clone(new Rectangle(0, 0, 160, 120), PixelFormat.Format32bppArgb);
        using var second = source.Clone(new Rectangle(0, 37, 160, 120), PixelFormat.Format32bppArgb);
        using var third = source.Clone(new Rectangle(0, 81, 160, 120), PixelFormat.Format32bppArgb);
        using var far = source.Clone(new Rectangle(0, 350, 160, 120), PixelFormat.Format32bppArgb);
        var a = new FrameSample(first); var b = new FrameSample(second); var c = new FrameSample(third);
        Check(FrameMatcher.Match(a, b) == new FrameMatch(MatchKind.Forward, 37), "known forward offset");
        Check(FrameMatcher.Match(b, c) == new FrameMatch(MatchKind.Forward, 44), "variable forward offset");
        Check(FrameMatcher.Match(b, a).Kind == MatchKind.Reverse, "reverse scrolling rejected");
        Check(FrameMatcher.Match(a, a).Kind == MatchKind.Unchanged, "stationary frame not appended");
        Check(FrameMatcher.Match(a, new FrameSample(far)).Kind == MatchKind.Uncertain, "missing overlap rejected");
        using (var textSource = new Bitmap(900, 3000))
        {
            using (var graphics = Graphics.FromImage(textSource))
            {
                graphics.Clear(Color.White);
                using var font = new Font("Segoe UI", 16);
                for (var row = 0; row < 60; row++)
                    graphics.DrawString($"Row {row:000} — article content, variable value {row * row + 7919}", font, Brushes.Black, 15, row * 50 + 10);
            }
            using var textFirst = textSource.Clone(new Rectangle(0, 0, 900, 700), PixelFormat.Format32bppArgb);
            foreach (var offset in new[] { 37, 80, 125, 150, 237, 350 })
            {
                using var textNext = textSource.Clone(new Rectangle(0, offset, 900, 700), PixelFormat.Format32bppArgb);
                Check(FrameMatcher.Match(new(textFirst), new(textNext)) == new FrameMatch(MatchKind.Forward, offset), "text-only article offset " + offset);
            }
            foreach (var height in new[] { 181, 317, 533, 700, 880, 947, 1137 })
            foreach (var offset in new[] { height / 9, height / 3, height / 2, height * 2 / 3 })
            {
                using var baseline = textSource.Clone(new Rectangle(0, 13, 900, height), PixelFormat.Format32bppArgb);
                using var next = textSource.Clone(new Rectangle(0, 13 + offset, 900, height), PixelFormat.Format32bppArgb);
                var match = FrameMatcher.Match(new(baseline), new(next));
                Check(match == new FrameMatch(MatchKind.Forward, offset), $"text viewport height={height}, offset={offset}, actual={match}");
            }
        }
        using var blank = new Bitmap(160, 120); using (var g = Graphics.FromImage(blank)) g.Clear(Color.White);
        using var otherBlank = new Bitmap(160, 120); using (var g = Graphics.FromImage(otherBlank)) g.Clear(Color.LightGray);
        Check(FrameMatcher.Match(new(blank), new(otherBlank)).Kind == MatchKind.Uncertain, "untextured content rejected");
        using var stripes = new Bitmap(160, 240);
        for (var y = 0; y < stripes.Height; y++)
        for (var x = 0; x < stripes.Width; x++) stripes.SetPixel(x, y, y % 12 < 6 ? Color.White : Color.Black);
        using var stripeA = stripes.Clone(new Rectangle(0, 0, 160, 120), PixelFormat.Format32bppArgb);
        using var stripeB = stripes.Clone(new Rectangle(0, 3, 160, 120), PixelFormat.Format32bppArgb);
        Check(FrameMatcher.Match(new(stripeA), new(stripeB)).Kind == MatchKind.Uncertain, "ambiguous repeated rows rejected");
        using var resized = new Bitmap(170, 120);
        Check(FrameMatcher.Match(a, new(resized)).Kind == MatchKind.Uncertain, "size change rejected");
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        try { FrameMatcher.Match(a, b, cancellation.Token); throw new Exception("Cancellation was ignored."); } catch (OperationCanceledException) { _checks++; }
        string cache;
        using (var store = new ScrollImageStore(first))
        {
            cache = store.DirectoryPath;
            Check(store.Append(second, b, 37) && store.Append(third, c, 44), "append strips");
            Check(store.Height == 201 && store.Count == 3, "height and strip count");
            using (var result = store.Build()) AssertPixels(result, source, 201);
            Check(store.Undo() && store.Height == 157, "undo last strip");
            Check(FrameMatcher.Match(store.LastSample, c).Offset == 44, "undo restores alignment baseline");
            Check(store.Append(third, c, 44), "resume after undo");
            Check(!store.CanAppend(int.MaxValue) && !store.Append(third, c, 120), "invalid offsets and oversized output rejected");
            Check(store.LastSample.Gray.Length == c.Gray.Length, "only current signature retained in memory");
            Check(Directory.GetFiles(cache, "*.sample").Length == store.Count, "undo signatures cached on disk");
        }
        Check(!Directory.Exists(cache), "temporary cache cleaned");
        using (var store = new ScrollImageStore(first))
        {
            for (var i = 1; i < ScrollImageStore.MaxSegments; i++) Check(store.Append(first, a, 1), "small strips within segment budget");
            Check(!store.Append(first, a, 1), "segment budget enforced");
        }
        var area = new Rectangle(-1600, 0, 1600, 1000);
        var region = new Rectangle(-1500, 200, 1200, 650);
        var toolbar = ScrollCaptureForm.ToolbarBounds(region, new Size(850, 180), new[] { area });
        Check(toolbar is Rectangle rect && area.Contains(rect) && !rect.IntersectsWith(region), "toolbar avoids selection on negative-coordinate monitor");
        Check(ScrollCaptureForm.ToolbarBounds(area, new Size(850, 180), new[] { area }) is null, "full-screen selection without toolbar space rejected");

        var workArea = new Rectangle(0, 0, 1200, 800);
        var centerSelection = new Rectangle(400, 150, 450, 590);
        var controls = new Rectangle(300, 40, 584, 94);
        var right = ScrollProgressPreview.FindBounds(centerSelection, controls, [workArea], 96);
        Check(right is { } rightBounds && rightBounds.Left > centerSelection.Right && workArea.Contains(rightBounds) &&
            !rightBounds.IntersectsWith(controls), "capture progress fits on the right without covering the selection or toolbar");
        var rightSelection = new Rectangle(630, 150, 570, 590);
        var left = ScrollProgressPreview.FindBounds(rightSelection, controls, [workArea], 144);
        Check(left is { } leftBounds && leftBounds.Right < rightSelection.Left && workArea.Contains(leftBounds) &&
            !leftBounds.IntersectsWith(controls), "capture progress uses the left side when the right has no space at higher DPI");
        var wideSelection = new Rectangle(0, 100, 1200, 430);
        var beside = ScrollProgressPreview.FindBounds(wideSelection, controls, [workArea], 96);
        Check(beside is { } besideBounds && besideBounds.Top > wideSelection.Bottom && workArea.Contains(besideBounds),
            "a full-width capture can show progress below the selection");
        Check(ScrollProgressPreview.FindBounds(workArea, controls, [workArea], 96) is null,
            "capture progress stays out of a full-screen selection");
    }

    private static void FixedEdgeMatching()
    {
        const int height = 1576;
        var random = new Random(116);
        var document = new byte[(height * 3) * FrameSample.Columns]; random.NextBytes(document);
        FrameSample Sample(int offset, int leftEdge, int rightEdge, bool corruptInterior = false)
        {
            var gray = new byte[height * FrameSample.Columns];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < FrameSample.Columns; x++)
            {
                gray[y * FrameSample.Columns + x] = x < leftEdge || x >= FrameSample.Columns - rightEdge
                    ? (byte)((y * 37 + x * 11) % 256)
                    : corruptInterior && x >= 10 && x <= 36 ? (byte)((y * 43 + x * 13) % 256)
                    : document[(y + offset) * FrameSample.Columns + x];
            }
            return new FrameSample(338, height, gray);
        }
        foreach (var (left, right) in new[] { (0, 6), (3, 3), (6, 0), (0, 0) })
        foreach (var offset in new[] { 150, 450, 750 })
        {
            var a = Sample(0, left, right); var b = Sample(offset, left, right);
            Check(FrameMatcher.Match(a, b) == new FrameMatch(MatchKind.Forward, offset), $"narrow long capture aligns with fixed edges: {left}/{right}, offset={offset}");
            Check(FrameMatcher.Match(b, a).Kind == MatchKind.Reverse, "fixed edge matching still rejects reverse scrolling");
            Check(FrameMatcher.Match(a, a).Kind == MatchKind.Unchanged, "stationary matching keeps full frame comparison");
        }
        Check(FrameMatcher.Match(Sample(0, 0, 6), Sample(2400, 0, 6)).Kind == MatchKind.Uncertain, "fixed scrollbar does not create a match when content has no overlap");
        Check(FrameMatcher.Match(Sample(0, 0, 6), Sample(450, 0, 6, true)).Kind == MatchKind.Uncertain, "changed interior cannot be hidden by edge exclusion");
        var blankA = new byte[height * FrameSample.Columns]; var blankB = new byte[blankA.Length];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < FrameSample.Columns; x++)
        {
            blankA[y * FrameSample.Columns + x] = x < 42 ? (byte)255 : (byte)(y % 256);
            blankB[y * FrameSample.Columns + x] = x < 42 ? (byte)255 : (byte)((y + 31) % 256);
        }
        Check(FrameMatcher.Match(new(338, height, blankA), new(338, height, blankB)).Kind == MatchKind.Uncertain, "moving scrollbar alone cannot prove article scrolling");
        var repeatedA = new byte[height * FrameSample.Columns]; var repeatedB = new byte[repeatedA.Length];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < FrameSample.Columns; x++)
        {
            repeatedA[y * FrameSample.Columns + x] = (byte)((y % 42 < 8 ? 20 : 240) + x % 5);
            repeatedB[y * FrameSample.Columns + x] = (byte)(((y + 150) % 42 < 8 ? 20 : 240) + x % 5);
        }
        Check(FrameMatcher.Match(new(338, height, repeatedA), new(338, height, repeatedB)).Kind == MatchKind.Uncertain, "repeated rows remain ambiguous after fixed-edge adjustment");
        foreach (var offset in new[] { 150, 450, 750 })
        {
            var baseline = Sample(0, 0, 6);
            var next = Sample(offset, 0, 6);
            for (var y = 0; y < height; y++)
            for (var x = 0; x < 42; x++)
                next.Gray[y * FrameSample.Columns + x] = (byte)Math.Min(255, next.Gray[y * FrameSample.Columns + x] + 6);
            Check(FrameMatcher.Match(baseline, next) == new FrameMatch(MatchKind.Forward, offset), "unique repaint offset verified despite moderate residual: " + offset);
        }
        var noisyMissingOverlap = Sample(2400, 0, 6);
        for (var i = 0; i < noisyMissingOverlap.Gray.Length; i++)
            noisyMissingOverlap.Gray[i] = (byte)Math.Min(255, noisyMissingOverlap.Gray[i] + 6);
        Check(FrameMatcher.Match(Sample(0, 0, 6), noisyMissingOverlap).Kind == MatchKind.Uncertain, "moderate repaint tolerance does not accept non-overlap");
        for (var i = 0; i < repeatedB.Length; i++) repeatedB[i] = (byte)Math.Min(255, repeatedB[i] + 6);
        Check(FrameMatcher.Match(new(338, height, repeatedA), new(338, height, repeatedB)).Kind == MatchKind.Uncertain, "moderate repaint tolerance does not accept ambiguous repetition");
    }

    private static void ScrollModePreference()
    {
        var directory = Directory.CreateTempSubdirectory("SnipLite-scroll-mode-");
        var previousContext = SynchronizationContext.Current;
        var captureContext = new ScrollModeTestContext();
        SynchronizationContext.SetSynchronizationContext(captureContext);
        try
        {
            var selection = Screen.PrimaryScreen!.WorkingArea.Location + new Size(40, 180);
            var host = new FakeHost { Selection = new Rectangle(selection, new Size(240, 160)) };

            using (var plugin = LoadPlugin())
            {
                OpenCapture(plugin, expected: true, changeTo: false);
                OpenCapture(plugin, expected: false);
            }

            using (var plugin = LoadPlugin())
                OpenCapture(plugin, expected: false, changeTo: true);
            using (var plugin = LoadPlugin())
                OpenCapture(plugin, expected: true);

            ScrollCapturePlugin LoadPlugin()
            {
                var plugin = new ScrollCapturePlugin();
                plugin.Initialize(new ScrollModeContext(host, directory.FullName));
                return plugin;
            }

            void OpenCapture(ScrollCapturePlugin plugin, bool expected, bool? changeTo = null)
            {
                bool? openedInAutomaticMode = null;
                host.OnStyleWindow = form =>
                {
                    if (form is not ScrollCaptureForm) return;
                    form.Shown += (_, _) =>
                    {
                        var toggle = Descendants(form).OfType<ScrollToggle>().Single();
                        openedInAutomaticMode = toggle.Checked;
                        if (changeTo is bool value) toggle.Checked = value;
                        form.BeginInvoke(form.Close);
                    };
                };
                using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var capture = plugin.CaptureAsync(host, cancellation.Token);
                var deadline = Environment.TickCount64 + 6000;
                while (!capture.IsCompleted && Environment.TickCount64 < deadline)
                {
                    Application.DoEvents();
                    captureContext.Drain();
                    Thread.Sleep(1);
                }
                Check(capture.IsCompleted, "capture closes after inspecting the initial scroll mode");
                using var result = capture.GetAwaiter().GetResult();
                Check(openedInAutomaticMode == expected, $"new capture restores automatic scrolling = {expected}; got {openedInAutomaticMode}");
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
            directory.Delete(recursive: true);
        }
    }

    private sealed class ScrollModeTestContext : SynchronizationContext
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _callbacks = new();

        public override void Post(SendOrPostCallback callback, object? state) => _callbacks.Enqueue(() => callback(state));

        internal void Drain()
        {
            while (_callbacks.TryDequeue(out var action)) action();
        }
    }

    private sealed class ScrollModeContext(IPluginHost host, string directory) : IPluginContext
    {
        public IPluginHost Host => host;
        public string DataDirectory => directory;
        public IDisposable RegisterCaptureProvider(ICaptureProvider provider) => new CancellationTokenSource();

        public IDisposable RegisterCommand(PluginCommand command) => throw new NotSupportedException();
        public IDisposable RegisterImageProcessor(IImageProcessor processor) => throw new NotSupportedException();
        public IDisposable RegisterOutputProvider(IOutputProvider provider) => throw new NotSupportedException();
    }


    private static void CaptureLifecycle()
    {
        var pace = new ScrollStepSize(800);
        static void ObserveStep(ScrollStepSize size, int offset)
        {
            size.Issued(size.Notches);
            size.Observe(offset);
        }
        Check(pace.Notches == 1, "automatic scrolling calibrates with one notch");
        pace.Issued(1);
        Check(!pace.CanProbe, "an unmeasured wheel distance cannot budget extra scrolling");
        pace.Observe(120);
        Check(pace.Notches == 3, "calibrated scrolling advances close to half the viewport");
        ObserveStep(pace, 360);
        Check(pace.Notches == 3, "stable scroll pace retains overlap");
        ObserveStep(pace, 600);
        Check(pace.Notches == 2, "larger-than-expected scrolling reduces next step");
        pace.Reset(); ObserveStep(pace, 10); ObserveStep(pace, 30); ObserveStep(pace, 50);
        Check(pace.Notches == 6, "small system scroll distance has bounded acceleration");
        pace.Reset(); Check(pace.Notches == 1, "resume recalibrates scroll distance");
        var shortViewport = new ScrollStepSize(180); ObserveStep(shortViewport, 120);
        Check(shortViewport.Notches == 1, "short viewport keeps small scroll steps");
        shortViewport.Issued(1);
        Check(!shortViewport.CanProbe, "short viewport has no room for another notch");
        var target = new FakeScrollTarget();
        using (var controller = new AutoScrollController(target))
        {
            Check(controller.Start() && controller.Step(3) && target.Steps == 1 && target.LastNotches == 3, "automatic scroll sends calibrated distance without pointer state");
            target.Available = false;
            Check(!controller.Step() && target.Steps == 1, "covered target receives no wheel message");
            target.Available = true; target.AcceptsWheel = false;
            Check(!controller.Step(), "scroll dispatch failure reported");
            target.AcceptsWheel = true;
            controller.Dispose();
            Check(!controller.Step() && target.Steps == 2, "disposed controller cannot send more input");
            Check(controller.Start() && controller.Step(), "resume reuses original target");
        }
        for (var run = 0; run < 2; run++)
        {
            using var session = new ScrollCaptureForm(new FakeHost(), new Rectangle(100, 100, 64, 100), CancellationToken.None);
            var completion = ScrollCapturePlugin.ObserveCompletion(session);
            var image = new PluginImage(new Bitmap(64, 201));
            typeof(ScrollCaptureForm).GetField("_result", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(session, image);
            // Exercise the modeless FormClosed -> Dispose ordering without opening a desktop window.
            typeof(Form).GetMethod("OnFormClosed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(session, new object[] { new FormClosedEventArgs(CloseReason.UserClosing) });
            session.Dispose();
            using var result = completion.GetAwaiter().GetResult();
            Check(ReferenceEquals(result, image) && result.Image.Height == 201, "completed image survives modeless session disposal, run " + run);
            Check(session.TakeResult() is null, "completed image ownership transferred once");
        }
    }

    private static void ScrollTargetRecovery()
    {
        var api = new FakeScrollWindows();
        var region = new Rectangle(100, 100, 800, 600);
        var target = new WindowScrollTarget(region, api);
        Check(api.Point == new Point(500, 400), "scroll target uses selection content center, away from scrollbar");
        using var controller = new AutoScrollController(target);
        Check(controller.Start() && controller.Step(3) && api.SentTo == 11 && api.Notches == 3, "scroll dispatch targets selected original content");
        api.Child = 12;
        Check(controller.Step() && api.SentTo == 12, "recreated content child is rebound within original root");
        api.HitRoot = 2;
        var count = api.Messages;
        Check(!controller.Step() && controller.CanRetry && api.Messages == count, "temporary covering window receives no scroll input");
        api.HitRoot = 1;
        Check(controller.Step() && controller.Failure.Length == 0, "uncovering original target recovers and clears stale failure");
        api.Bounds = api.Bounds with { X = 1 };
        Check(!controller.CheckTarget() && !controller.CanRetry && controller.Failure.Contains("moved"), "real content movement pauses immediately");
        api.Bounds = new Rectangle(0, 0, 1200, 900); api.IsMinimized = true;
        Check(!controller.CheckTarget() && !controller.CanRetry && controller.Failure.Contains("minimized"), "minimized target is not retried");
        api.IsMinimized = false; api.IsVisible = false;
        Check(!controller.CheckTarget() && !controller.CanRetry, "hidden target is unavailable");
        api.IsVisible = true; api.IsAlive = false;
        Check(!controller.CheckTarget() && !controller.CanRetry, "closed target is unavailable");
        api.IsAlive = true; api.Error = 1460;
        Check(!controller.Step() && controller.CanRetry && controller.Failure.Contains("1460"), "timeout has bounded recovery and precise diagnostic");
        api.Error = 5;
        Check(!controller.Step() && !controller.CanRetry && controller.Failure.Contains("win32=5"), "access denied is not endlessly retried");
        var wait = new ScrollTargetWait();
        Check(wait.ShouldWait(true, 100) && wait.ShouldWait(true, 2099) && !wait.ShouldWait(true, 2100), "temporary occlusion has a finite two-second grace");
        wait.Reset(); Check(wait.ShouldWait(true, 10000), "recovery starts a fresh grace period for later transient failures");
        Check(!wait.ShouldWait(false, 10001), "permanent failures never receive retry grace");

        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        void Field(ScrollCaptureForm form, string name, object value) => typeof(ScrollCaptureForm).GetField(name, flags)!.SetValue(form, value);
        T Value<T>(ScrollCaptureForm form, string name) => (T)typeof(ScrollCaptureForm).GetField(name, flags)!.GetValue(form)!;
        void Tick(ScrollCaptureForm form)
        {
            var task = (Task)typeof(ScrollCaptureForm).GetMethod("SampleAsync", flags)!.Invoke(form, null)!;
            var deadline = Environment.TickCount64 + 10000;
            while (!task.IsCompleted && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(1); }
            Check(task.IsCompleted, "capture sample completes within bounded test timeout"); task.GetAwaiter().GetResult();
        }
        using var source = new Bitmap(160, 500);
        var random = new Random(71);
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++) source.SetPixel(x, y, Color.FromArgb(random.Next(256), random.Next(256), random.Next(256)));
        using (var host = new RecoveryHost(source))
        using (var session = new ScrollCaptureForm(host, new Rectangle(0, 0, 160, 120), CancellationToken.None, host.Target))
        {
            using var first = host.CaptureRegion(new Rectangle(0, 0, 160, 120));
            Field(session, "_store", new ScrollImageStore(first));
            var scrolling = new AutoScrollController(host.Target); scrolling.Start(); Field(session, "_scroller", scrolling);
            Field(session, "_awaitingScroll", true); Field(session, "_scrollIssuedAt", Environment.TickCount64 - 1000);
            host.Target.Available = false; host.Target.Retryable = true;
            var captures = host.Captures;
            Tick(session);
            Check(!Value<bool>(session, "_paused") && Value<bool>(session, "_waitingForTarget") && host.Captures == captures && host.Target.Steps == 0,
                "transient covering neither samples covered pixels nor permanently pauses");
            host.Target.Available = true; Tick(session);
            Check(!Value<bool>(session, "_waitingForTarget") && !Value<bool>(session, "_paused") && host.Captures == captures + 1 && host.Target.Steps == 0,
                "recovery samples outstanding scroll without sending a duplicate wheel");
            host.Target.Available = false;
            Value<ScrollTargetWait>(session, "_targetWait").ShouldWait(true, Environment.TickCount64 - 3000);
            Tick(session);
            Check(Value<bool>(session, "_paused"), "persistent covering pauses after grace expires");
            host.Target.Available = true; Field(session, "_unchangedAttempts", 2);
            var pause = Descendants(session).OfType<SnipLite.ScrollCapture.ScrollButton>().Single(b => b.Glyph == "resume");
            typeof(Control).GetMethod("OnClick", flags)!.Invoke(pause, new object[] { EventArgs.Empty });
            Check(!Value<bool>(session, "_paused") && Value<int>(session, "_unchangedAttempts") == 0, "resume clears stale end-of-content detection");
            Check(Value<bool>(session, "_awaitingScroll"), "resume confirms current position before another wheel");
            host.Target.Steps = 0;
            Field(session, "_scrollIssuedAt", Environment.TickCount64 - 1000); Tick(session); Tick(session);
            Check(host.Target.Steps == 0, "resuming at baseline does not scroll before confirming alignment");
        }
        using (var host = new RecoveryHost(source))
        using (var session = new ScrollCaptureForm(host, new Rectangle(0, 0, 160, 120), CancellationToken.None, host.Target))
        {
            using var first = host.CaptureRegion(new Rectangle(0, 0, 160, 120));
            Field(session, "_store", new ScrollImageStore(first));
            var scrolling = new AutoScrollController(host.Target); scrolling.Start(); Field(session, "_scroller", scrolling);
            host.Target.Retryable = true; host.Target.OnStep = () => { host.Offset = 30; return false; };
            Tick(session);
            Check(Value<bool>(session, "_awaitingScroll") && !Value<bool>(session, "_paused"), "timed-out wheel may already have been delivered");
            Field(session, "_scrollIssuedAt", Environment.TickCount64 - 1000);
            Tick(session); Tick(session); Tick(session);
            Check(host.Target.Steps == 1 && Value<ScrollImageStore>(session, "_store").Height == 150,
                "delivered timeout is stitched once without retrying scroll or skipping content");
            var finish = Descendants(session).OfType<SnipLite.ScrollCapture.ScrollButton>().Single(b => b.Glyph == "finish");
            var enabledChanges = 0; finish.EnabledChanged += (_, _) => enabledChanges++;
            Field(session, "_scrollIssuedAt", Environment.TickCount64 - 1000);
            Tick(session); Tick(session);
            Check(enabledChanges == 0, "sampling does not flash finish button enabled state every timer tick");
        }
        foreach (var detailReturns in new[] { true, false })
        {
            var tallRegion = new Rectangle(0, 0, 160, 250);
            using var host = new RecoveryHost(source);
            using var session = new ScrollCaptureForm(host, tallRegion, CancellationToken.None, host.Target);
            using var first = host.CaptureRegion(tallRegion);
            var store = new ScrollImageStore(first);
            Field(session, "_store", store);
            using var scrolling = new AutoScrollController(host.Target);
            scrolling.Start();
            Field(session, "_scroller", scrolling);
            host.Target.OnStep = () =>
            {
                host.Offset += host.Target.LastNotches * 50;
                host.Blank = host.Target.Steps == 2 || host.Target.Steps == 3 && !detailReturns;
                return true;
            };

            void Samples(int count)
            {
                Field(session, "_scrollIssuedAt", Environment.TickCount64 - 1000);
                for (var i = 0; i < count; i++) Tick(session);
            }

            Tick(session); Samples(3);
            Check(store.Height == 300, "first wheel establishes a 50 px per notch calibration");
            Tick(session); Samples(5);
            Check(host.Target.Steps == 3 && host.Target.LastNotches == 1 && store.Height == 300,
                "blank frame triggers one notch while the accepted image is retained");
            Samples(detailReturns ? 3 : 5);
            if (detailReturns)
            {
                Check(store.Height == 450 && !Value<bool>(session, "_paused"), "new detail confirms the whole 150 px movement");
                using var result = store.Build();
                AssertPixels(result, source, 450);
            }
            else
            {
                Check(store.Height == 300 && Value<bool>(session, "_paused") && host.Target.Steps == 3,
                    "persistent blank stops at the overlap limit without appending or issuing another notch");
            }
        }

        using (var host = new RecoveryHost(source))
        using (var session = new ScrollCaptureForm(host, new Rectangle(0, 0, 160, 120), CancellationToken.None, host.Target))
        {
            using var first = host.CaptureRegion(new Rectangle(0, 0, 160, 120));
            var store = new ScrollImageStore(first);
            Field(session, "_store", store);
            using var scrolling = new AutoScrollController(host.Target);
            scrolling.Start();
            Field(session, "_scroller", scrolling);
            Tick(session);
            Tick(session); Tick(session); Tick(session);
            Check(host.Target.Steps == 1 && Value<bool>(session, "_awaitingScroll") && Value<int>(session, "_unchangedAttempts") == 0,
                "the old frame remaining visible does not trigger another wheel or count toward end of page");
            host.Offset = 9;
            Tick(session); Tick(session);
            host.Offset = 24;
            Tick(session); Tick(session);
            Check(store.Count == 1, "movement restarts the stability check before any append");
            Field(session, "_scrollIssuedAt", Environment.TickCount64);
            Tick(session);
            Check(store.Count == 2 && store.Height == 144 &&
                host.Messages.Any(message => message.Contains("wheel to stable frame=") &&
                    message.Contains("capture=") && message.Contains("match=") && message.Contains("write=")),
                "a stable changed frame stitches immediately and reports stage timings");
            using var result = store.Build();
            AssertPixels(result, source, 144);
        }

        var manualRegion = new Rectangle(0, 0, 160, 120);
        using (var host = new RecoveryHost(source))
        using (var session = new ScrollUiPreview(host, manualRegion, host.Target) { Location = new Point(-20000, -20000) })
        {
            session.Show();
            using var first = host.CaptureRegion(manualRegion);
            var store = new ScrollImageStore(first);
            Field(session, "_store", store);
            Field(session, "_outline", new CaptureOutline(manualRegion, Color.Blue));
            var automatic = Descendants(session).OfType<ScrollToggle>().Single();
            var progressField = typeof(ScrollCaptureForm).GetField("_progress", flags)!;
            typeof(ScrollCaptureForm).GetMethod("UpdateProgress", flags)!.Invoke(session, new object[] { first });
            var progress = (ScrollProgressPreview)progressField.GetValue(session)!;
            Check(automatic.Checked && progress.Visible && progress.CapturedHeight == manualRegion.Height && progress.LatestHeight == 0,
                "the first captured frame is visible before the first automatic step");
            automatic.Checked = false;
            Check(ReferenceEquals(progress, progressField.GetValue(session)) && progress.Visible,
                "switching to manual keeps the same progress window");

            foreach (var offset in new[] { 30, 60, 90 })
            {
                host.Offset = offset;
                Tick(session);
                Check(store.Height == manualRegion.Height + offset, "manual captures moving frames without waiting for repeated samples");
                Check(progress.CapturedHeight == store.Height && progress.LatestHeight == 30,
                    "the preview highlights and measures each accepted strip");
            }
            Tick(session);
            Check(store.Count == 4, "manual ignores a duplicate of an accepted frame");

            host.Blank = true;
            for (var i = 0; i < 6; i++) Tick(session);
            Check(store.Count == 4 && !Value<bool>(session, "_paused") &&
                host.Messages.Count(message => message.Contains("Manual scroll frame skipped")) == 1,
                "manual skips repeated blank frames without pausing or replacing the stitch reference");

            host.Blank = false;
            host.Offset = 230;
            Tick(session);
            Check(store.Count == 4 && !Value<bool>(session, "_paused"), "manual keeps capturing after a jump without overlap");
            Check(progress.CapturedHeight == manualRegion.Height + 90,
                "blank and rejected frames leave the preview at the last accepted height");

            host.Offset = 50;
            Tick(session);
            Check(store.Count == 4 && !Value<bool>(session, "_paused"), "scrolling back through captured content does not grow or pause the result");
            host.Offset = 90;
            Tick(session);
            Check(store.Count == 4, "returning to the last accepted viewport does not duplicate it");
            host.Offset = 120;
            Tick(session);
            Check(store.Count == 5 && store.Height == 240, "manual resumes automatically from the original reference");

            var undo = Descendants(session).OfType<SnipLite.ScrollCapture.ScrollButton>().Single(button => button.Glyph == "undo");
            undo.PerformClick();
            Check(progress.CapturedHeight == 210, "undo removes the last strip from the live preview");
            automatic.Checked = true;
            Check(ReferenceEquals(progress, progressField.GetValue(session)) && progress.Visible && progress.CapturedHeight == 210,
                "switching to automatic keeps the same accepted progress visible");
            automatic.Checked = false;
            Descendants(session).OfType<SnipLite.ScrollCapture.ScrollButton>().Single(button => button.Glyph == "resume").PerformClick();
            Tick(session);

            host.Offset = 145;
            var completion = ScrollCapturePlugin.ObserveCompletion(session);
            var finish = (Task)typeof(ScrollCaptureForm).GetMethod("FinishAsync", flags)!.Invoke(session, null)!;
            var deadline = Environment.TickCount64 + 10000;
            while (!finish.IsCompleted && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(1); }
            Check(finish.IsCompleted && completion.IsCompleted, "finishing manual capture completes within timeout");
            finish.GetAwaiter().GetResult();
            using var result = completion.GetAwaiter().GetResult();
            Check(result is not null && result.Image.Height == 265 && host.Target.Steps == 0,
                "manual finish captures the last visible movement and never sends scrolling input");
            AssertPixels(result!.Image, source, 265);
            Check(progress.IsDisposed, "closing the session disposes its progress preview");
        }


        var footerRegion = new Rectangle(0, 0, 160, 180);
        using (var host = new RecoveryHost(source) { FooterHeight = 36 })
        using (var session = new ScrollCaptureForm(host, footerRegion, CancellationToken.None, host.Target))
        {
            using var first = host.CaptureRegion(footerRegion);
            var store = new ScrollImageStore(first);
            Field(session, "_store", store);
            using var scrolling = new AutoScrollController(host.Target);
            scrolling.Start();
            Field(session, "_scroller", scrolling);
            host.Target.OnStep = () => { host.Offset += host.Target.LastNotches * 45; return true; };

            void CaptureStep()
            {
                Tick(session);
                Tick(session); Tick(session); Tick(session);
            }

            CaptureStep();
            Check(store.FixedEdges.Bottom == 36 && store.Height == 225, $"the first accepted movement confirms and relocates the fixed footer: {store.FixedEdges}, {store.Height}");
            CaptureStep();
            Check(host.Target.LastNotches == 1 && store.Count == 3 && store.Height == 270,
                $"the smaller moving region controls subsequent scroll steps: {store.Count} strips, {store.Height} px");
            using (var result = store.Build())
            {
                using var body = result.Clone(new Rectangle(0, 0, 160, 234), PixelFormat.Format32bppArgb);
                AssertPixels(body, source, 234);
                Check(result.GetPixel(80, 245) == first.GetPixel(80, 155), "the original stationary footer is visible at the very end");
            }
            Check(store.Undo() && store.FixedEdges.Bottom == 36 && store.Height == 225, "undoing an appended strip keeps the confirmed footer");
            Check(store.Undo() && store.FixedEdges == Padding.Empty && store.Height == 180, "undoing to the first frame restores the full selection");
            using var original = store.Build();
            for (var y = 0; y < first.Height; y++)
                Check(first.GetPixel(80, y) == original.GetPixel(80, y), "original screenshot pixels are restored after undo");
        }
        FixedEdgesComposition(Tick, automatic: true);
        FixedEdgesComposition(Tick, automatic: false);
    }

    private sealed class FakeScrollWindows : IScrollWindowApi
    {
        internal nint Child = 11, HitRoot = 1, SentTo;
        internal bool IsAlive = true, IsVisible = true, IsMinimized;
        internal Rectangle Bounds = new(0, 0, 1200, 900);
        internal Point Point;
        internal int Notches, Messages, Error;
        public nint At(Point point) { Point = point; return Child; }
        public nint Root(nint window) => HitRoot;
        public bool Exists(nint window) => IsAlive;
        public bool Visible(nint window) => IsVisible;
        public bool Minimized(nint window) => IsMinimized;
        public Rectangle? ClientBounds(nint window) => Bounds;
        public bool Wheel(nint control, Point point, int notches, out int error)
        { SentTo = control; Notches = notches; Messages++; error = Error; return error == 0; }
    }

    private sealed class RecoveryHost(Bitmap source) : IPluginHost, IDisposable
    {
        internal readonly FakeScrollTarget Target = new();
        internal int Offset, Captures;
        internal bool Blank;
        internal int FooterHeight;
        internal Func<int, Bitmap>? CaptureFrame;
        internal List<string> Messages { get; } = [];
        public string Language => "en-US";
        public Bitmap CaptureRegion(Rectangle region)
        {
            Captures++;
            if (CaptureFrame is { } captureFrame) return captureFrame(Offset);
            var frame = Blank ? new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb)
                : source.Clone(new Rectangle(0, Offset, region.Width, region.Height), PixelFormat.Format32bppArgb);
            if (!Blank && FooterHeight == 0) return frame;
            using var graphics = Graphics.FromImage(frame);
            if (Blank) graphics.Clear(Color.White);
            if (FooterHeight > 0)
            {
                var top = frame.Height - FooterHeight;
                graphics.FillRectangle(Brushes.LightGray, 0, top, frame.Width, FooterHeight);
                graphics.FillRectangle(Brushes.White, 16, top + 5, 120, FooterHeight - 10);
                graphics.FillRectangle(Brushes.DimGray, 104, top + 10, 20, FooterHeight - 20);
            }
            return frame;
        }
        public Task<Rectangle?> SelectRegionAsync(CancellationToken token) => Task.FromResult<Rectangle?>(null);
        public Task<PluginImage?> SelectImageAsync(CancellationToken token) => Task.FromResult<PluginImage?>(null);
        public Task PreviewImageAsync(PluginImage image, CancellationToken token) => Task.CompletedTask;
        public void StyleWindow(Form form) { }
        public void Log(string message, Exception? exception = null) => Messages.Add(message);
        public void Dispose() { }
    }

    private static void ScrollUi()
    {
        var artifacts = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "scroll-ui-checks");
        Directory.CreateDirectory(artifacts);
        var originalLanguage = SnipLite.Localization.LanguageService.CurrentLanguage;
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        try
        {
            foreach (var language in new[] { "zh-CN", "zh-TW", "en-US" })
            foreach (var dark in new[] { false, true })
            {
                SnipLite.Localization.LanguageService.Configure(language);
                using var theme = AppTheme.Override(dark);
                var host = new PluginHostServices(new AppSettings(), (_, _) => { });
                using var form = new ScrollUiPreview(host)
                { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
                form.Show(); Application.DoEvents(); form.PerformLayout();
                var card = Descendants(form).OfType<ScrollCard>().Single();
                var buttons = Descendants(form).OfType<SnipLite.ScrollCapture.ScrollButton>().ToArray();
                Check(form.ClientRectangle.Contains(card.Bounds) && card.Width > 0, "plugin card fits themed window");
                foreach (Control control in card.Controls)
                {
                    Check(card.ClientRectangle.Contains(control.Bounds), $"plugin control fits card: {language} / {control.GetType().Name}: control={control.Bounds}, card={card.ClientRectangle}, client={form.ClientSize}, dpi={form.DeviceDpi}");
                    Check(!card.Controls.Cast<Control>().Any(other => other != control && other.Bounds.IntersectsWith(control.Bounds)), "plugin controls do not overlap");
                }
                foreach (var button in buttons)
                {
                    var label = TextRenderer.MeasureText(button.Text, button.Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                    Check(button.Width >= label + (int)(34 * form.DeviceDpi / 96f), "plugin action text and icon fit: " + button.Text);
                }
                Check(buttons.Single(b => b.Glyph == "finish").Primary, "finish action uses primary treatment");
                Check(form.BackColor == AppTheme.Current.Window && ScrollPalette.For(card).Dark == dark, "plugin inherits host theme through public StyleWindow API");
                using var first = new Bitmap(500, 400);
                var store = new ScrollImageStore(first);
                typeof(ScrollCaptureForm).GetField("_store", flags)!.SetValue(form, store);
                typeof(ScrollCaptureForm).GetMethod("UpdateButtons", flags)!.Invoke(form, null);
                typeof(ScrollCaptureForm).GetMethod("SetStatus", flags)!.Invoke(form, new object[] { language.StartsWith("zh") ? "正在自动滚动，鼠标可自由移动，可随时暂停或完成。" : "Scrolling automatically. The pointer can move freely; pause or finish at any time." });
                foreach (var paused in new[] { false, true })
                {
                    if (paused) typeof(Control).GetMethod("OnClick", flags)!.Invoke(buttons.Single(b => b.Glyph == "pause"), new object[] { EventArgs.Empty });
                    using var snapshot = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(snapshot, new Rectangle(Point.Empty, form.Size));
                    snapshot.Save(Path.Combine(artifacts, $"scroll-{language}-{(dark ? "dark" : "light")}-{(paused ? "paused" : "capturing")}.png"));
                }
                var reason = (string)typeof(ScrollCaptureForm).GetMethod("AlignmentFailure", flags)!.Invoke(form, new object[] { AlignmentStatus.Ambiguous })!;
                typeof(ScrollCaptureForm).GetMethod("SetStatus", flags)!.Invoke(form, new object[] { reason });
                var status = Descendants(form).OfType<ScrollStatus>().Single();
                var textWidth = status.Width - (int)(20 * form.DeviceDpi / 96f) - (int)(10 * form.DeviceDpi / 96f);
                Check(TextRenderer.MeasureText(status.Text, status.Font).Width <= textWidth, $"pause message fits {language}");
                var fallback = new PluginText("Captured {0:N0} px · {1}", "已截 {0:N0} 像素 · {1}", "已截 {0:N0} 像素 · {1}").Get(host.Language);
                Check(status.Text == string.Format(fallback, store.Height, reason) && status.AccessibleName == status.Text,
                    "when no preview is shown, the toolbar exposes the accepted height and plain-language pause message");
                using var diagnostic = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(diagnostic, new Rectangle(Point.Empty, form.Size));
                diagnostic.Save(Path.Combine(artifacts, $"scroll-{language}-{(dark ? "dark" : "light")}-alignment.png"));
                Check(!typeof(ScrollCaptureForm).Assembly.GetReferencedAssemblies().Any(a => a.Name == "SnipLite"), "plugin UI has no host implementation dependency");
            }
        }
        finally { SnipLite.Localization.LanguageService.Configure(originalLanguage); }
    }

    private static void FixedEdgesComposition(Action<ScrollCaptureForm> tick, bool automatic)
    {
        const int width = 252, height = 210, offset = 38;
        var edges = new Padding(29, 23, 31, 28);
        var frameSize = new Size(width, height);
        var body = StationaryEdges.Body(frameSize, edges);
        using var content = new Bitmap(body.Width, body.Height + 2 * offset, PixelFormat.Format32bppArgb);
        var random = new Random(121);
        Color Ink() => Color.FromArgb(random.Next(256), random.Next(256), random.Next(256));
        for (var y = 0; y < content.Height; y++)
        for (var x = 0; x < content.Width; x++)
            content.SetPixel(x, y, Ink());
        using var first = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            first.SetPixel(x, y, body.Contains(x, y) ? content.GetPixel(x - body.Left, y - body.Top) : Ink());

        Bitmap Frame(int start)
        {
            var frame = new Bitmap(first);
            using var graphics = Graphics.FromImage(frame);
            graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            graphics.SetClip(body);
            graphics.DrawImageUnscaled(content, body.X, body.Y - start);
            return frame;
        }

        using var second = Frame(offset);
        using var third = Frame(2 * offset);
        third.SetPixel(13, height - 8, Color.Magenta);
        var confirmed = StationaryEdges.Find(first, second, offset);
        Check(confirmed == edges, $"all four stationary edges use precise screen coordinates: {confirmed}");

        using var host = new RecoveryHost(content)
        {
            CaptureFrame = start => new Bitmap(start == 0 ? first : start == offset ? second : third)
        };
        var region = new Rectangle(Point.Empty, frameSize);
        using var session = new ScrollUiPreview(host, region, host.Target) { Location = new Point(-20000, -20000) };
        session.Show();
        var store = new ScrollImageStore(first);
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(ScrollCaptureForm).GetField("_store", flags)!.SetValue(session, store);
        typeof(ScrollCaptureForm).GetField("_outline", flags)!.SetValue(session, new CaptureOutline(region, Color.Blue));
        typeof(ScrollCaptureForm).GetMethod("UpdateProgress", flags)!.Invoke(session, new object[] { first });
        var progress = (ScrollProgressPreview)typeof(ScrollCaptureForm).GetField("_progress", flags)!.GetValue(session)!;
        if (automatic)
        {
            var scrolling = new AutoScrollController(host.Target);
            scrolling.Start();
            typeof(ScrollCaptureForm).GetField("_scroller", flags)!.SetValue(session, scrolling);
            host.Target.OnStep = () => { host.Offset += offset; return true; };
            for (var i = 0; i < 8; i++) tick(session);
        }
        else
        {
            Descendants(session).OfType<ScrollToggle>().Single().Checked = false;
            host.Offset = offset;
            tick(session);
            host.Offset = 2 * offset;
            tick(session);
        }
        var mode = automatic ? "Automatic" : "Manual";
        Check(host.Target.Steps == (automatic ? 2 : 0) && store.Count == 3 && store.FixedEdges == edges,
            $"{mode} capture confirms and uses all four edges: {store.Count} frames, {store.FixedEdges}");
        Check(progress.Visible && progress.CapturedHeight == store.Height && progress.LatestHeight == offset &&
            !progress.Bounds.IntersectsWith(region), $"{mode} capture updates its preview outside the capture region");
        using var result = store.Build();
        Check(result.Size == new Size(width, height + offset * 2), "fixed regions are kept once within the original width");
        for (var y = 0; y < result.Height; y++)
        for (var x = 0; x < width; x++)
        {
            var expected = y >= result.Height - edges.Bottom ? third.GetPixel(x, y - offset * 2)
                : y < edges.Top ? first.GetPixel(x, y)
                : x >= body.Left && x < body.Right ? content.GetPixel(x - body.Left, y - body.Top)
                : y < body.Bottom ? first.GetPixel(x, y) : Color.White;
            var actual = result.GetPixel(x, y);
            if (actual.ToArgb() != expected.ToArgb())
                throw new InvalidOperationException($"fixed-edge composition differs at ({x}, {y}): {actual} vs {expected}");
        }
        Check(store.Undo(), "undo removes the last scroll distance with fixed edges");
        using var shorter = store.Build();
        Check(shorter.Height == height + offset && shorter.GetPixel(13, shorter.Height - 8) == second.GetPixel(13, height - 8),
            "undo restores the footer from the prior accepted frame");

        using var blankBefore = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var blankAfter = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(blankBefore)) graphics.Clear(Color.White);
        using (var graphics = Graphics.FromImage(blankAfter)) graphics.Clear(Color.White);
        Check(StationaryEdges.Find(blankBefore, blankAfter, offset) == Padding.Empty,
            "flat blank space alone does not identify any fixed region");
    }

    private static void ScrollOverlayCapture()
    {
        var host = new PluginHostServices(new AppSettings(), (_, _) => { });
        var workArea = Screen.PrimaryScreen!.WorkingArea;
        using var background = new Form
        {
            StartPosition = FormStartPosition.Manual, FormBorderStyle = FormBorderStyle.None,
            Bounds = Rectangle.Inflate(workArea, -16, -16), BackColor = Color.White,
            ShowInTaskbar = false, TopMost = true
        };
        background.Show();
        var selection = new Rectangle(background.Left + 16, background.Top + background.Height / 2, 260, 128);
        using var toolbar = new ScrollUiPreview(host, selection);
        toolbar.Location = new Point(selection.Left, selection.Top - toolbar.Height - 8);
        _ = toolbar.Handle;
        toolbar.Location = new Point(selection.Left, selection.Top - toolbar.Height - 8);
        using var outline = new CaptureOutline(selection, Color.Blue);
        using var progress = new ScrollProgressPreview(host)
        {
            Bounds = new Rectangle(selection.Right + 9, selection.Top, 194, 142)
        };
        Check(background.Bounds.Contains(selection) && background.Bounds.Contains(toolbar.Bounds) &&
            background.Bounds.Contains(outline.Bounds) && background.Bounds.Contains(progress.Bounds),
            "the live capture fixture fits on the current display");
        using var expected = ReadPixels();
        Check(expected.GetPixel(0, 0).ToArgb() == Color.White.ToArgb() &&
            expected.GetPixel(selection.Width - 1, selection.Height - 1).ToArgb() == Color.White.ToArgb(),
            "the test background is visible to the plugin screen grab");

        toolbar.Show(background);
        toolbar.Location = new Point(selection.Left, selection.Top - toolbar.Height - 8);
        outline.Show(toolbar);
        progress.Show(toolbar);
        Check(!toolbar.Bounds.IntersectsWith(selection) && !progress.Bounds.IntersectsWith(selection),
            "the control panel and progress window remain outside the selection at native DPI");
        using var actual = ReadPixels();
        var differences = CountDifferences(expected, actual);
        Check(differences == 0, $"visible capture windows leave all selection pixels intact ({differences} changed)");

        using (AppTheme.Override(!AppTheme.Current.Dark))
        {
            using var afterThemeChange = ReadPixels();
            differences = CountDifferences(expected, afterThemeChange);
            Check(differences == 0, $"reapplying the host theme leaves all selection pixels intact ({differences} changed)");
        }

        Bitmap ReadPixels()
        {
            Application.DoEvents();
            Check(DwmFlush() == 0, "DWM has presented the current test windows");
            return host.CaptureRegion(selection);
        }

        static int CountDifferences(Bitmap reference, Bitmap capture)
        {
            var different = 0;
            for (var y = 0; y < reference.Height; y++)
            for (var x = 0; x < reference.Width; x++)
                if (reference.GetPixel(x, y).ToArgb() != capture.GetPixel(x, y).ToArgb()) different++;
            return different;
        }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmFlush();


    private static void ScrollReviewSession()
    {
        using var source = new Bitmap(160, 500);
        var random = new Random(71);
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
            source.SetPixel(x, y, Color.FromArgb(random.Next(256), random.Next(256), random.Next(256)));
        var region = new Rectangle(0, 0, 160, 120);
        using var host = new RecoveryHost(source);
        using var session = new ScrollCaptureForm(host, region, CancellationToken.None, host.Target, autoScroll: false);
        using var first = host.CaptureRegion(region);
        var store = new ScrollImageStore(first);
        var type = typeof(ScrollCaptureForm);
        type.GetField("_store", CaptureMembers)!.SetValue(session, store);
        void Tick()
        {
            var task = (Task)type.GetMethod("SampleAsync", CaptureMembers)!.Invoke(session, null)!;
            var deadline = Environment.TickCount64 + 5000;
            while (!task.IsCompleted && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(1); }
            Check(task.IsCompleted, "capture or review frame completes");
            task.GetAwaiter().GetResult();
        }
        foreach (var offset in new[] { 40, 80, 120 })
        {
            host.Offset = offset;
            Tick();
        }
        Check(store.Tail == 120 && store.ViewTop == 120, "viewport follows appended frames");
        host.Offset = 80;
        Tick();
        Check(store.ViewTop == 80 && store.Tail == 120, "manual reverse moves the viewport without appending");
        host.Offset = 120;
        Tick();
        Check(store.ViewTop == 120, "returning to the tail restores the active viewport");
        using var outline = new CaptureOutline(region, Color.Blue);
        type.GetField("_outline", CaptureMembers)!.SetValue(session, outline);
        using var preview = (ScrollProgressPreview)type.GetMethod("CreateProgress", CaptureMembers)!.Invoke(session, null)!;
        _ = preview.Handle;
        preview.ClientSize = new Size(194, 410);
        preview.UpdateImage(store, null);
        var bounds = preview.ImageBounds;
        var clickX = bounds.Left + bounds.Width / 2;
        var clickY = bounds.Top + bounds.Height / 2;
        void Mouse(string method, int row) => typeof(ScrollProgressPreview).GetMethod(method, CaptureMembers)!
            .Invoke(preview, [new MouseEventArgs(MouseButtons.Left, 1, clickX, row, 0)]);
        void Leave() => typeof(ScrollProgressPreview).GetMethod("OnMouseLeave", CaptureMembers)!.Invoke(preview, [EventArgs.Empty]);
        Mouse("OnMouseDown", clickY);
        Mouse("OnMouseUp", clickY);
        var captures = host.Captures;
        Tick();
        using var rendered = new Bitmap(outline.Width, outline.Height);
        outline.DrawToBitmap(rendered, outline.ClientRectangle);
        Check(host.Captures == captures && rendered.GetPixel(33, 93) == source.GetPixel(30, 150),
            "review renders the requested rows in the capture frame without sampling the desktop");
        Leave();
        Check(store.ViewTop == 120 && outline.Region is { } rim && !rim.IsVisible(33, 93),
            "leaving the thumbnail uncovers the original page before sampling");
        type.GetField("_outline", CaptureMembers)!.SetValue(session, null);
        host.Offset = 160;
        Tick();
        Check(host.Captures == captures + 1 && store.Tail == 160, "scrolling after review appends the next original frame");
        type.GetField("_paused", CaptureMembers)!.SetValue(session, true);
        preview.UpdateImage(store, null);
        Mouse("OnMouseDown", clickY);
        Mouse("OnMouseUp", clickY);
        Leave();
        Tick();
        Check(host.Captures == captures + 1 && store.ViewTop == store.Tail, "leaving review preserves an explicit pause");

        type.GetField("_paused", CaptureMembers)!.SetValue(session, false);
        Descendants(session).OfType<ScrollToggle>().Single().Checked = true;
        type.GetField("_outline", CaptureMembers)!.SetValue(session, outline);
        Mouse("OnMouseDown", preview.ImageBounds.Top - 4);
        Leave();
        Tick();
        Check(host.Captures == captures + 1 && host.Target.Steps == 0 && outline.Region is null,
            "a grip dragged outside the thumbnail keeps reviewing until release");
        Mouse("OnMouseUp", -5);
        Check(outline.Region is not null, "releasing a grip outside restores the original page");
        for (var i = 0; i < 4; i++) Tick();
        Check(host.Target.Steps == 1, "automatic capture resumes scrolling the original target after review");
    }

    private static void ProgressPreviewPaint()
    {
        var artifacts = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "scroll-ui-checks");
        Directory.CreateDirectory(artifacts);
        var host = new PluginHostServices(new AppSettings { DisplayLanguage = "zh-CN" }, (_, _) => { });
        using var theme = AppTheme.Override(false);
        using var first = new Bitmap(270, 580);
        using (var graphics = Graphics.FromImage(first))
        {
            graphics.Clear(Color.FromArgb(232, 239, 247));
            using var font = new Font("Microsoft YaHei UI", 18, FontStyle.Bold);
            using var body = new Font("Microsoft YaHei UI", 12);
            graphics.DrawString("第一屏", font, Brushes.Black, 20, 95);
            graphics.DrawString("截图选区内的内容", body, Brushes.Black, 20, 150);
        }
        using var next = new Bitmap(270, 580);
        using (var graphics = Graphics.FromImage(next))
        {
            graphics.Clear(Color.White);
            using var background = new SolidBrush(Color.FromArgb(232, 243, 238));
            graphics.FillRectangle(background, 0, 355, next.Width, 200);
            using var font = new Font("Microsoft YaHei UI", 18, FontStyle.Bold);
            using var body = new Font("Microsoft YaHei UI", 12);
            graphics.DrawString("最新拼接内容", font, Brushes.Black, 20, 400);
            graphics.DrawString("选区向下滚动后新增的一段", body, Brushes.Black, 20, 456);
            graphics.FillRectangle(Brushes.SlateGray, 0, 555, next.Width, 25);
        }

        using var store = new ScrollImageStore(first);
        using var preview = new ScrollProgressPreview(host) { Location = new(-20000, -20000) };
        _ = preview.Handle;
        var scale = preview.DeviceDpi / 96f;
        int Px(int value) => (int)Math.Round(value * scale);
        preview.ClientSize = new Size(Px(194), Px(410));
        preview.UpdateImage(store, first);
        Check(store.Append(next, new FrameSample(next), 200, new Padding(0, 0, 0, 25)), "paint fixture appends new content with a fixed footer");
        preview.UpdateImage(store, next);
        var bounds = preview.ImageBounds;
        Check(preview.ClientRectangle.Contains(bounds) && preview.CapturedHeight == 780 && preview.LatestHeight == 200 &&
            Math.Abs(bounds.Width / (double)bounds.Height - 270d / 780) < .01,
            "the progress window includes the first row even for tall captures");
        using var bitmap = new Bitmap(preview.Width, preview.Height);
        preview.DrawToBitmap(bitmap, preview.ClientRectangle);
        var markX = preview.ClientSize.Width / 2;
        var head = bitmap.GetPixel(markX, bounds.Top + Px(12));
        var tail = bitmap.GetPixel(markX, bounds.Top + bounds.Height / 2);
        Check(tail.B - tail.R > head.B - head.R + 20 && store.ViewTop == 200,
            "the light blue viewport follows the active frame");
        Check(bitmap.GetPixel(markX, bounds.Bottom - Px(5)).R < 150, "fixed footer is visible below the final strip");
        bitmap.Save(Path.Combine(artifacts, "scroll-progress-zh-CN.png"));
        void Mouse(string method, int y) => typeof(ScrollProgressPreview).GetMethod(method, CaptureMembers)!
            .Invoke(preview, [new MouseEventArgs(MouseButtons.Left, 1, markX, y, 0)]);
        var requested = false;
        preview.ReviewRequested += () => requested = true;
        Mouse("OnMouseDown", bounds.Top + Px(12));
        Mouse("OnMouseUp", bounds.Top + Px(12));
        Check(requested && store.ViewTop == 0, "clicking near the top reviews the first frame");
        preview.DrawToBitmap(bitmap, preview.ClientRectangle);
        Check(bitmap.GetPixel(markX, bounds.Top + Px(12)).R < head.R - 20, "the blue viewport moves with navigation");
        var distance = bounds.Height / 5;
        Mouse("OnMouseDown", bounds.Top - Px(4));
        Mouse("OnMouseMove", bounds.Top - Px(4) + distance);
        Mouse("OnMouseUp", bounds.Top - Px(4) + distance);
        Mouse("OnMouseDown", bounds.Bottom + Px(4));
        Mouse("OnMouseUp", bounds.Bottom + Px(4) - distance);
        Check(Math.Abs(store.KeepTop - 156) < 3 && Math.Abs(store.KeepBottom - 624) < 3,
            "dragging both grips selects the middle three fifths of the original pixels");
        using var result = store.Build();
        Check(result.Height == store.KeepBottom - store.KeepTop && result.Width == 270 &&
            result.GetPixel(10, 0) == first.GetPixel(10, store.KeepTop) &&
            result.GetPixel(10, result.Height - 1) == next.GetPixel(10, store.KeepBottom - 201),
            "export uses the selected rows across a strip boundary without tint or scaling");
        using var footer = store.ReadRows(755, 780);
        Check(footer.GetPixel(20, 0).ToArgb() == Color.SlateGray.ToArgb(), "review can read a footer-only slice");
        Check(store.Undo() && store.KeepBottom == 580 && store.ViewTop == 0, "undo clamps the viewport and trim");
        preview.UpdateImage(store, null);
        Check(preview.CapturedHeight == 580, "undo refreshes the overview");
    }

    private static void PreviewForeground()
    {
        using var input = new PluginImage(new Bitmap(64, 400));
        var settings = new AppSettings();
        var host = new PluginHostServices(settings, (_, _) => { });
        using var preview = new PluginImagePreview(input, settings, (_, _) => { }, host, null, CancellationToken.None)
        { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        var shown = false;
        var topmost = false;
        var iconsFit = false;
        var zoomWorks = false;
        preview.Shown += (_, _) =>
        {
            try
            {
                shown = true;
                topmost = preview.TopMost;
                var toolbar = Descendants(preview).OfType<ToolStrip>().Single();
                var actions = toolbar.Items.OfType<ToolStripButton>().ToArray();
                iconsFit =
                    actions.Select(button => button.Name).SequenceEqual(
                        new[] { "copy", "save", "fit-width", "fit-image", "actual", "zoom-out", "zoom-in" }) &&
                    actions.All(button =>
                    button.DisplayStyle == ToolStripItemDisplayStyle.Image &&
                    !string.IsNullOrWhiteSpace(button.AccessibleName) &&
                    button.AccessibleName == button.ToolTipText &&
                    toolbar.ClientRectangle.Contains(button.Bounds));
                var viewport = Descendants(preview).OfType<ZoomImageViewport>().Single();
                var startingZoom = viewport.Zoom;
                actions.Single(button => button.Name == "zoom-in").PerformClick();
                zoomWorks = viewport.Zoom > startingZoom;
                actions.Single(button => button.Name == "fit-width").PerformClick();
                zoomWorks &= Math.Abs(viewport.Zoom - startingZoom) < .00001;
            }
            finally { preview.BeginInvoke(preview.Close); }
        };
        preview.ShowDialog();
        Check(shown && topmost, "the first visible preview is raised above other windows");
        Check(iconsFit, "the shared preview shows seven accessible icon buttons without overflow");
        Check(zoomWorks, "the shared preview icons keep their zoom and fit actions");
    }

    private static void PreviewUi()
    {
        var artifacts = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "preview-ui-checks");
        Directory.CreateDirectory(artifacts);
        using var input = new PluginImage(new Bitmap(800, 6000));
        using (var g = Graphics.FromImage(input.Image))
        {
            g.Clear(Color.White);
            using var font = new Font("Segoe UI", 18);
            for (var row = 0; row < 120; row++)
            {
                using var back = new SolidBrush(row % 2 == 0 ? Color.FromArgb(232, 241, 252) : Color.White);
                g.FillRectangle(back, 0, row * 50, 800, 50);
                g.DrawString($"Row {row:000} — Preview zoom and pan — {row * 71}", font, Brushes.Black, 20, row * 50 + 8);
            }
        }
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var originalLanguage = SnipLite.Localization.LanguageService.CurrentLanguage;
        try
        {
            foreach (var language in new[] { "zh-CN", "en-US", "de" })
            foreach (var dark in new[] { false, true })
            {
                SnipLite.Localization.LanguageService.Configure(language);
                using var theme = AppTheme.Override(dark);
                var published = new List<(Size Size, bool Pin)>();
                var settings = new AppSettings { DisplayLanguage = language };
                var host = new PluginHostServices(settings, (_, _) => { });
                using (var form = new PluginImagePreview(input, settings, (image, pin) => published.Add((image.Image.Size, pin)), host, null, CancellationToken.None)
                { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) })
                {
                    form.Show(); Application.DoEvents();
                    var view = Descendants(form).OfType<ZoomImageViewport>().Single();
                    var tools = Descendants(form).OfType<ToolStrip>().Single();
                    ToolStripButton Button(string icon) => (ToolStripButton)tools.Items[icon]!;
                    ToolStripMenuItem MenuItem(string icon) => view.ContextMenuStrip!.Items.OfType<ToolStripMenuItem>()
                        .Single(item => Equals(item.Tag, "fluent:" + icon));
                    Check(view.FitMode == ImageFitMode.Width && view.Zoom <= 1 && view.AutoScrollMinSize.Height > view.Height, "long preview opens at readable fit width");
                    Check(view.ImageBounds.Width <= view.ClientSize.Width, "fit width avoids horizontal overflow");
                    view.Fit(ImageFitMode.Image); Application.DoEvents();
                    Check(view.ImageBounds.Width <= view.ClientSize.Width && view.ImageBounds.Height <= view.ClientSize.Height, "fit image shows whole long capture");
                    Button("zoom-in").PerformClick();
                    Check(view.FitMode == ImageFitMode.Manual, "zoom buttons switch from fit mode to manual");
                    view.SetZoom(2); view.AutoScrollPosition = new Point(160, 700);
                    var anchor = new Point(view.ClientSize.Width / 2, view.ClientSize.Height / 2);
                    var before = view.ImagePoint(anchor);
                    view.SetZoom(2.4, anchor); Application.DoEvents();
                    var after = view.ImagePoint(anchor);
                    Check(Math.Abs(before.X - after.X) < 1 && Math.Abs(before.Y - after.Y) < 1, "zoom preserves image point beneath pointer");
                    var position = view.AutoScrollPosition;
                    form.ClientSize = new Size(form.ClientSize.Width + 50, form.ClientSize.Height + 40); Application.DoEvents();
                    Check(view.Zoom == 2.4 && view.AutoScrollPosition == position, "resize preserves manual zoom and scroll position");
                    view.SetZoom(double.PositiveInfinity); Check(view.Zoom == 2.4, "invalid zoom ignored");
                    view.SetZoom(100); Check(view.Zoom == ZoomImageViewport.MaxZoom && !Button("zoom-in").Enabled, "upper zoom bound updates button state");
                    view.SetZoom(0); Check(view.Zoom == ZoomImageViewport.MinZoom && !Button("zoom-out").Enabled, "lower zoom bound updates button state");
                    view.SetZoom(2); view.AutoScrollPosition = new Point(100, 300);
                    var startScroll = view.AutoScrollPosition;
                    typeof(Control).GetMethod("OnMouseDown", flags)!.Invoke(view, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 250, 250, 0) });
                    typeof(Control).GetMethod("OnMouseMove", flags)!.Invoke(view, new object[] { new MouseEventArgs(MouseButtons.Left, 0, 210, 200, 0) });
                    typeof(Control).GetMethod("OnMouseUp", flags)!.Invoke(view, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 210, 200, 0) });
                    Check(view.AutoScrollPosition.X < startScroll.X && view.AutoScrollPosition.Y < startScroll.Y, "drag pans long image horizontally and vertically");
                    MenuItem("pin").PerformClick(); Button("copy").PerformClick();
                    Check(published.SequenceEqual(new[] { (new Size(800, 6000), true), (new Size(800, 6000), false) }), "zoom preserves original pixels for pin and copy");
                    MenuItem("crop").PerformClick(); Application.DoEvents();
                    var numbers = Descendants(form).OfType<NumericUpDown>().ToArray();
                    numbers[0].Value = 100; numbers[1].Value = 200;
                    Descendants(form).OfType<FluentButton>().Single().PerformClick();
                    Button("copy").PerformClick();
                    Check(published.Last() == (new Size(800, 5700), false), "crop exports pixel dimensions independently of zoom");
                    Check(input.Image.Size == new Size(800, 6000), "preview crop leaves borrowed source intact");
                    MenuItem("crop").PerformClick(); Button("fit-width").PerformClick(); Application.DoEvents();
                    var message = Message.Create(form.Handle, 0x100, 0, 0);
                    var keyArgs = new object[] { message, Keys.Control | Keys.D0 };
                    Check((bool)typeof(PluginImagePreview).GetMethod("ProcessCmdKey", flags)!.Invoke(form, keyArgs)! && view.Zoom == 1, "Ctrl+0 resets actual size");
                    keyArgs[1] = Keys.Add;
                    Check((bool)typeof(PluginImagePreview).GetMethod("ProcessCmdKey", flags)!.Invoke(form, keyArgs)! && Math.Abs(view.Zoom - 1.2) < .00001, "plus key zooms preview");
                    if (language == "zh-CN")
                    {
                        view.SetZoom(1.5); Application.DoEvents();
                        using var enlarged = new Bitmap(form.Width, form.Height);
                        form.DrawToBitmap(enlarged, new Rectangle(Point.Empty, form.Size));
                        enlarged.Save(Path.Combine(artifacts, $"preview-zoomed-{(dark ? "dark" : "light")}.png"));
                    }
                    foreach (var small in new[] { false, true })
                    {
                        if (small) form.Size = form.MinimumSize;
                        Button("fit-width").PerformClick(); Application.DoEvents();
                        foreach (ToolStripItem item in tools.Items)
                            Check(tools.ClientRectangle.Contains(item.Bounds), "preview toolbar items stay inside toolbar on resize");
                        Check(!view.Bounds.IntersectsWith(tools.Bounds), "preview toolbar leaves image viewport clear");
                            using var snapshot = new Bitmap(form.Width, form.Height);
                        form.DrawToBitmap(snapshot, new Rectangle(Point.Empty, form.Size));
                        snapshot.Save(Path.Combine(artifacts, $"preview-{language}-{(dark ? "dark" : "light")}-{(small ? "small" : "normal")}.png"));
                        MenuItem("crop").PerformClick(); Application.DoEvents();
                        var cropPanel = (FlowLayoutPanel)typeof(PluginImagePreview).GetField("_cropPanel", flags)!.GetValue(form)!;
                        Check(cropPanel.Visible && !cropPanel.Bounds.IntersectsWith(view.Bounds), "crop panel reserves space above image");
                        foreach (Control control in cropPanel.Controls) Check(cropPanel.ClientRectangle.Contains(control.Bounds), "crop editors fit narrow preview");
                        var cropButton = cropPanel.Controls.OfType<FluentButton>().Single();
                        Check(cropButton.Width > TextRenderer.MeasureText(cropButton.Text, cropButton.Font).Width + (int)(18 * form.DeviceDpi / 96f), "crop action text fits without ellipsis");
                        if (language == "zh-CN" && small)
                        {
                            using var cropSnapshot = new Bitmap(form.Width, form.Height);
                            form.DrawToBitmap(cropSnapshot, new Rectangle(Point.Empty, form.Size));
                            cropSnapshot.Save(Path.Combine(artifacts, $"preview-crop-{(dark ? "dark" : "light")}.png"));
                        }
                        MenuItem("crop").PerformClick(); Application.DoEvents();
                    }
                    Check(form.FormBorderStyle == FormBorderStyle.Sizable && form.MinimizeBox && form.MaximizeBox && form.ControlBox,
                        "preview uses native window sizing and caption controls");
                    form.WindowState = FormWindowState.Maximized; Application.DoEvents();
                    Check(form.WindowState == FormWindowState.Maximized, "preview can maximize");
                    var screen = Screen.FromHandle(form.Handle);
                    Check(screen.WorkingArea.Contains(form.RectangleToScreen(form.ClientRectangle)),
                        "maximized preview client fits the monitor work area");
                    form.WindowState = FormWindowState.Normal; Application.DoEvents();
                    Check(form.WindowState == FormWindowState.Normal, "preview restores from maximized");
                    keyArgs[1] = Keys.Escape;
                    Check((bool)typeof(PluginImagePreview).GetMethod("ProcessCmdKey", flags)!.Invoke(form, keyArgs)! && form.IsDisposed,
                        "Escape closes the preview");
                }
                Check(input.Image.GetPixel(10, 10).A == 255, "preview disposal does not dispose source image");
            }
        }
        finally { SnipLite.Localization.LanguageService.Configure(originalLanguage); }
    }

    private sealed class ScrollUiPreview(IPluginHost host, Rectangle? region = null, IScrollTarget? target = null)
        : ScrollCaptureForm(host, region ?? new Rectangle(100, 100, 500, 400), CancellationToken.None, target)
    {
        // Establish real native child visibility for rendering without starting capture or scrolling.
        protected override void OnShown(EventArgs e) { }
    }

    private sealed class FakeScrollTarget : IScrollTarget
    {
        public bool Available = true;
        public bool AcceptsWheel = true;
        public bool Retryable;
        public bool CanRetry => Retryable;
        public string Failure => "test target unavailable";
        public Func<bool>? OnStep;
        public int Steps;
        public int LastNotches;
        public bool IsAvailable() => Available;
        public bool SendWheel(int notches) { Steps++; LastNotches = notches; return OnStep?.Invoke() ?? AcceptsWheel; }
    }

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    internal static string ScrollPluginRoot() => Path.GetDirectoryName(ScrollPluginDirectory())!;
    private static string ScrollPluginDirectory()
    {
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while (repo is not null && !File.Exists(Path.Combine(repo.FullName, "SnipLite.slnx"))) repo = repo.Parent;
        return Path.Combine(repo!.FullName, "src/SnipLite.ScrollCapture/bin/Release/net10.0-windows");
    }

    private static void CaptureKeyboard()
    {
        var screen = Screen.PrimaryScreen!.Bounds;
        var selection = new Rectangle(screen.Left + 120, screen.Top + 80, 320, 220);
        var settings = new AppSettings { DisplayLanguage = "en-US", DetectElements = false, DetectWindows = false, ShowCrosshair = false };
        using var form = new CaptureForm(screen, CaptureMode.Snip, settings, selection);
        form.Show();
        Application.DoEvents();
        form.Update();
        var toolbar = form.AccessibilityObject;
        var buttons = Enumerable.Range(0, Math.Max(0, toolbar.GetChildCount())).Select(i => toolbar.GetChild(i)!).ToArray();
        Check(buttons.Any(button => button.Role == AccessibleRole.PushButton), "capture exposes its toolbar actions to assistive technology");
        Check(buttons.Length == AnnotationBar.BuiltInButtons.Length && buttons.All(button => !string.IsNullOrWhiteSpace(button.Name)),
            "every visible command has an accessible name");
        Check(buttons[8].State.HasFlag(AccessibleStates.Unavailable), "undo is disabled before any annotation");
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var handler = typeof(CaptureForm).GetMethod("ProcessCmdKey", flags)!;
        bool Key(Keys key) => (bool)handler.Invoke(form, [Message.Create(form.Handle, 0x0100, IntPtr.Zero, IntPtr.Zero), key])!;
        Check(Key(Keys.Tab) && toolbar.GetFocused()?.Name == buttons[0].Name, "Tab enters the toolbar");
        Check(Key(Keys.Right) && toolbar.GetFocused()?.Name == buttons[1].Name, "Right focuses the next tool");
        Check(Key(Keys.Space) && buttons[1].State.HasFlag(AccessibleStates.Selected), "Space activates the focused tool");
        form.Update();
        Check(toolbar.GetChildCount() > buttons.Length, "context options enter the accessibility tree");
        var colorWell = Enumerable.Range(0, toolbar.GetChildCount()).Select(toolbar.GetChild)
            .Single(child => child?.Name == UiText.T("选择颜色"))!;
        Check((colorWell.State & (AccessibleStates.Collapsed | AccessibleStates.Expanded)) == 0,
            "the current color is a direct picker action instead of an expandable palette");

        Check(Key(Keys.Shift | Keys.Tab) && toolbar.GetFocused()?.Role != AccessibleRole.PushButton, "Shift+Tab returns to the canvas");
        buttons[0].DoDefaultAction();
        Check(buttons[0].State.HasFlag(AccessibleStates.Selected), "the accessible action uses the same command path");

        Key(Keys.H);
        var marker = new MarkerShape { Opacity = 30 };
        var shapes = (List<Shape>)typeof(CaptureForm).GetField("_shapes", flags)!.GetValue(form)!;
        shapes.Add(marker);
        typeof(CaptureForm).GetMethod("SelectAnnotation", flags)!.Invoke(form, [marker]);
        form.Update();
        var slider = Enumerable.Range(0, toolbar.GetChildCount()).Select(toolbar.GetChild)
            .Single(child => child?.Role == AccessibleRole.Slider)!;
        slider.Select(AccessibleSelection.TakeFocus);
        Check(Key(Keys.Right) && slider.Value == "31%" && marker.Opacity == 31,
            "the keyboard slider applies the change to the selected marker");
        Key(Keys.Control | Keys.Z);
        Check(shapes.OfType<MarkerShape>().Single().Opacity == 30, "the keyboard slider change is undoable");

        typeof(CaptureForm).GetMethod("EnsureTranslationPanel", flags)!.Invoke(form, null);
        var panel = form.Controls.OfType<TranslationPanel>().Single();
        panel.Show();
        form.Update();
        slider.Select(AccessibleSelection.TakeFocus);
        Check(Key(Keys.Tab) && panel.ContainsFocus, "Tab moves from the toolbar to the translation panel");
        var translationButton = panel.Controls.OfType<Button>().Single(button => button.Focused);
        var invoked = false;
        translationButton.Click += (_, _) => invoked = true;
        Check(Key(Keys.Shift | Keys.Tab) && !panel.ContainsFocus, "Shift+Tab leaves the translation panel at its first action");
        var last = panel.Controls.OfType<Button>().Where(button => button.CanSelect).MaxBy(button => button.TabIndex)!;
        last.Focus();
        Check(last.Focused && Key(Keys.Tab) && !panel.ContainsFocus, "Tab leaves the translation panel after its last action");

        using var enterProbe = new Button { TabIndex = 100 };
        enterProbe.Click += (_, _) => invoked = true;
        panel.Controls.Add(enterProbe);
        enterProbe.Focus();
        Check(enterProbe.Focused && Key(Keys.Enter) && invoked && !form.IsDisposed,
            "Enter invokes the focused translation action without confirming the capture");
        form.Close();

        using var ocr = new CaptureForm(screen, CaptureMode.Ocr, settings, selection);
        ocr.Show();
        Application.DoEvents();
        ocr.Update();
        var ocrBar = (AnnotationBar)typeof(CaptureForm).GetField("_bar", flags)!.GetValue(ocr)!;
        Check(ocrBar.EnterActionLabel("copy") is null, "dedicated OCR does not advertise Enter as Copy");
    }

    private static void PreferencesNavigation()
    {
        using var form = new PreferencesForm(new AppSettings { DisplayLanguage = "en-US" });
        form.Show();
        Application.DoEvents();

        var categories = form.Controls.OfType<FluentSettingsLayout.NavigationButton>().OrderBy(category => category.TabIndex).ToArray();
        var labels = new[] { "常规", "界面", "截屏", "贴图", "输出", "控制", "插件", "更新", "关于" };
        Check(categories.Length == labels.Length, "all nine preferences categories expose focusable controls");
        Check(categories.Select(category => category.AccessibilityObject.Name)
            .SequenceEqual(labels.Select(label => UiText.T(label, "en-US"))), "categories expose localized names in visual order");
        Check(categories.All(category => category.TabStop && category.CanSelect), "every category can receive keyboard focus");
        Check(categories[0].Checked && categories.Count(category => category.Checked) == 1, "General starts selected");
        var advanced = form.SelectNextControl(categories[0], true, true, true, false);
        Check(advanced && form.ActiveControl == categories[1],
            $"Tab traversal advances to the next category (advanced={advanced}, active={form.ActiveControl?.GetType().Name}, next={form.GetNextControl(categories[0], true)?.Text})");
        categories[1].AccessibilityObject.DoDefaultAction();
        Check(categories[1].Checked && categories.Count(category => category.Checked) == 1,
            "the accessible action selects the category exclusively");
        Check(categories[1].AccessibilityObject.State.HasFlag(AccessibleStates.Checked), "selected category exposes its state");
        form.SelectTab(PreferencesForm.PluginsTab);
        Check(categories[6].Checked && categories.Count(category => category.Checked) == 1,
            "programmatic navigation updates the accessible selection");

        var settings = new AppSettings { ToolbarButtonOrder = ["rect", "unavailable", "ellipse", "arrow"] };
        settings.HiddenToolbarButtons.Add("ellipse");
        using var preview = new ToolbarLayoutPreview(settings, []) { Bounds = new Rectangle(200, 150, 500, 110) };
        form.Controls.Add(preview);
        preview.OrderChanged += order => settings.ToolbarButtonOrder = order;
        Check(preview.TabStop, "toolbar order preview is reachable from the keyboard");
        preview.Focus();
        var onKeyDown = typeof(ToolbarLayoutPreview).GetMethod("OnKeyDown",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var moveRight = new KeyEventArgs(Keys.Control | Keys.Right);
        onKeyDown.Invoke(preview, [moveRight]);
        Check(moveRight.Handled && Array.IndexOf(settings.ToolbarButtonOrder, "arrow") < Array.IndexOf(settings.ToolbarButtonOrder, "rect"),
            "Ctrl+Right moves the focused item past the next visible item");
        Check(settings.ToolbarButtonOrder.Contains("unavailable") && settings.ToolbarButtonOrder.Contains("ellipse"),
            "keyboard reordering retains hidden and unavailable commands");
    }

    private static void PreferencesIntegration()
    {
        var directory = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "preferences-checks");
        Directory.CreateDirectory(directory);
        var preferences = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".json");
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var manager = new PluginManager(new FakeHost(), () => true, preferences);
        manager.Discover(ScrollPluginRoot());
        var official = manager.Records.Single();
        Check(official.Icon is not null, "disabled plugin row reads artwork from its package");
        Check(!official.Loaded && !official.Enabled && manager.Commands.Count == 0, "separate scrolling plugin starts disabled");
        Check(!typeof(AppSettings).Assembly.GetReferencedAssemblies().Any(n => n.Name == "SnipLite.ScrollCapture"), "host has no scrolling plugin assembly dependency");
        Check(new AppSettings().HiddenToolbarButtons.Count == 0, "all toolbar buttons visible by default");
        Check(JsonSerializer.Deserialize<AppSettings>("{\"HiddenToolbarButtons\":[\"rect\"]}")!.HiddenToolbarButtons.Contains("rect"), "individual visibility preference round-trips");
        foreach (var language in SnipLite.Localization.LanguageService.Languages)
        {
            var settings = new AppSettings { DisplayLanguage = language.Code };
            using var form = new PreferencesForm(settings, PreferencesForm.PluginsTab, manager)
            { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
            form.Show(); Application.DoEvents();
            var toggle = Descendants(form).OfType<FluentToggle>().Single();
            Check(toggle.Checked == official.Enabled, "plugin row reflects enable state: " + language.Code);
            var uninstall = Descendants(form).OfType<FluentButton>()
                .Single(button => button.Text == UiText.T("卸载插件", language.Code));
            Check(uninstall.Enabled && uninstall.Parent == toggle.Parent && uninstall.Left > toggle.Right &&
                uninstall.Anchor.HasFlag(AnchorStyles.Right), "uninstall is at the far right of the plugin row: " + language.Code);
            toggle.Checked = !official.Enabled;
            Application.DoEvents();
            Check(manager.Commands.Count == (official.Enabled ? 1 : 0), "plugin switch changes commands immediately: " + language.Code);
            using (var restartedPlugin = new PluginManager(new FakeHost(), () => true, preferences))
            {
                restartedPlugin.Discover(ScrollPluginRoot());
                Check(restartedPlugin.Commands.Count == (official.Enabled ? 1 : 0), "plugin switch persists across restart");
            }
            manager.SetEnabled(official, true); Application.DoEvents();
            form.SelectSubPage(0, 1);
            Check(Descendants(form).OfType<FluentToggle>().Count() == AnnotationBar.BuiltInButtons.Length + manager.Commands.Count, "individual built-in and enabled plugin toolbar switches");
            foreach (var tab in new[] { 0, PreferencesForm.PluginsTab })
            {
                form.SelectSubPage(tab, tab == 0 ? 1 : 0);
                var controls = Descendants(form).ToArray(); var scale = form.DeviceDpi / 96f;
                foreach (var size in new[] { new Size((int)(760 * scale), (int)(520 * scale)), new Size((int)(1160 * scale), (int)(800 * scale)) })
                {
                    form.ClientSize = size; Application.DoEvents();
                    Check(controls.SequenceEqual(Descendants(form)), "new preference pages retain controls during resize");
                    var tabs = form.Controls.OfType<FluentSettingsLayout.NavigationButton>().ToArray();
                    Check(tabs.Length == 9 && tabs.All(t => t.Bottom < form.ClientSize.Height - (int)(34 * scale)), "all nine navigation tabs fit");
                    Check(!tabs.Any(a => tabs.Any(b => a != b && a.Bounds.IntersectsWith(b.Bounds))), "plugin navigation does not overlap");
                    var scroller = form.Controls.OfType<Panel>().Single(panel => panel.AutoScroll);
                    Check(!scroller.HorizontalScroll.Visible, $"the preferences page reflows without horizontal scrolling ({tab}, {language.Code}, {scroller.ClientSize}, {scroller.DisplayRectangle}; {string.Join(", ", scroller.Controls.Cast<Control>().OrderByDescending(control => control.Right).Take(3).Select(control => $"{control.GetType().Name} {control.Bounds} {control.Text}"))})");
                    if (tab == 0 && language.Code == "zh-CN")
                    {
                        var preview = controls.OfType<ToolbarLayoutPreview>().Single();
                        var toolbar = (AnnotationBar)typeof(ToolbarLayoutPreview).GetField("_bar", flags)!.GetValue(preview)!;
                        var buttonBounds = AnnotationBar.BuiltInButtons.Select(button => button.Id)
                            .Concat(manager.Commands.Select(command => command.Id)).Select(toolbar.ItemBounds).ToArray();
                        Check(buttonBounds.All(bounds => !bounds.IsEmpty && bounds.Top == buttonBounds[0].Top),
                            "toolbar preview keeps built-in and plugin buttons on one row at every window width");

                        var selected = controls.OfType<FluentButton>().Single(button => button.Selected);
                        using var tabImage = new Bitmap(selected.Width, selected.Height);
                        selected.DrawToBitmap(tabImage, new Rectangle(Point.Empty, tabImage.Size));
                        var accent = AppTheme.Current.Accent.ToArgb();
                        Check(tabImage.GetPixel(tabImage.Width / 2, 0).ToArgb() == accent
                            && tabImage.GetPixel(tabImage.Width / 2, tabImage.Height - 1).ToArgb() == accent
                            && tabImage.GetPixel(0, tabImage.Height / 2).ToArgb() == accent
                            && tabImage.GetPixel(tabImage.Width - 1, tabImage.Height / 2).ToArgb() == accent,
                            "the selected subtab has a crisp accent border on all four sides");
                        if (size.Width < 1000 * scale)
                        {
                            using var narrow = new Bitmap(form.Width, form.Height);
                            form.DrawToBitmap(narrow, new Rectangle(Point.Empty, narrow.Size));
                            narrow.Save(Path.Combine(directory, "preferences-layout-narrow.png"));
                        }
                    }
                }
                if (language.Code == "zh-CN")
                {
                    using var image = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
                    image.Save(Path.Combine(directory, $"preferences-{tab}.png"));
                    if (tab == 0)
                    {
                        var preview = Descendants(form).OfType<ToolbarLayoutPreview>().Single();
                        var annotationBar = (AnnotationBar)typeof(ToolbarLayoutPreview).GetField("_bar", flags)!.GetValue(preview)!;
                        var command = manager.Commands.Single();
                        Check(ReferenceEquals(annotationBar.PluginButtons.Single().Icon, command.Icon), "toolbar preview uses the plugin's artwork");
                        Check(!annotationBar.ItemBounds(command.Id).IsEmpty && !annotationBar.ItemBounds("rect").IsEmpty, "toolbar preview initially shows plugin and built-in buttons");
                        var previewLocation = preview.PointToScreen(Point.Empty);
                        var page = (Panel)typeof(PreferencesForm).GetField("_page", flags)!.GetValue(form)!;
                        page.AutoScrollPosition = new Point(0, 10000); Application.DoEvents();
                        Check(page.AutoScrollPosition.Y < 0 && preview.PointToScreen(Point.Empty) == previewLocation, "toolbar preview stays visible when settings scroll");

                        settings.HiddenToolbarButtons = new HashSet<string> { command.Id };
                        preview.RefreshToolbar();
                        Check(annotationBar.ItemBounds(command.Id).IsEmpty && !annotationBar.ItemBounds("rect").IsEmpty, "toolbar preview hides the selected plugin button");
                        settings.HiddenToolbarButtons = AnnotationBar.BuiltInButtons.Select(button => button.Id).Append(command.Id).ToHashSet();
                        preview.RefreshToolbar();
                        Check(!annotationBar.Visible, "toolbar preview handles all buttons hidden");
                        settings.HiddenToolbarButtons = new HashSet<string> { "rect" };
                        preview.RefreshToolbar();
                        Check(annotationBar.ItemBounds("rect").IsEmpty && !annotationBar.ItemBounds(command.Id).IsEmpty, "toolbar preview hides a built-in button and restores the plugin button");
                        settings.HiddenToolbarButtons.Clear();
                        preview.RefreshToolbar();
                        using var pluginButtons = new Bitmap(form.Width, form.Height);
                        form.DrawToBitmap(pluginButtons, new Rectangle(Point.Empty, form.Size));
                        pluginButtons.Save(Path.Combine(directory, "preferences-plugin-buttons.png"));
                    }
                }
            }
        }
        PluginHotkeyPreferences(manager, official, preferences);
        File.Delete(preferences);
        var previewBar = new AnnotationBar
        {
            PluginButtons = manager.Commands.Select(c => (c.Id, c.Title.Get("zh-CN"), c.Icon)).ToArray()
        };
        previewBar.Layout(new Rectangle(80, 100, 1000, 500), new Size(1800, 900));
        using (var toolbar = new Bitmap(1800, 900))
        {
            using var graphics = Graphics.FromImage(toolbar); graphics.Clear(Color.WhiteSmoke); previewBar.Render(graphics);
            toolbar.Save(Path.Combine(directory, "toolbar-plugin-icon.png"));
        }
        var bar = new AnnotationBar { PluginButtons = new[] { ("plugin/capture", "Capture", (Image?)null) } };
        var selection = new Rectangle(80, 100, 600, 500); var screen = new Size(1200, 900);
        bar.Layout(selection, screen);
        var before = bar.MainBounds.Width;
        foreach (var (id, _) in AnnotationBar.BuiltInButtons)
        {
            bar.HiddenButtons = new HashSet<string> { id };
            bar.Layout(selection, screen);
            Check(bar.ItemBounds(id).IsEmpty && bar.MainBounds.Width < before, "hidden toolbar button removed from layout: " + id);
            Check(!bar.ItemBounds("plugin/capture").IsEmpty, "plugin button unaffected by built-in visibility");
        }
        bar.HiddenButtons = new HashSet<string> { "plugin/capture" }; bar.Layout(selection, screen);
        Check(bar.ItemBounds("plugin/capture").IsEmpty && !bar.ItemBounds("rect").IsEmpty, "plugin toolbar visibility is independent");
        bar.HiddenButtons = AnnotationBar.BuiltInButtons.Select(b => b.Id).Append("plugin/capture").ToHashSet(); bar.Layout(selection, screen);
        Check(!bar.Visible && bar.MainBounds.Height == 0, "all hidden buttons leave no clickable toolbar");
        bar.Status = "Recognition status"; bar.Layout(selection, screen);
        Check(bar.Visible && bar.MessageBounds.Height > 0 && bar.MainBounds.Height == 0, "button visibility preserves recognition status strip");
        bar.Status = "";
        bar.HiddenButtons = new HashSet<string>(); bar.PluginButtons = Enumerable.Range(0, 25).Select(i => ($"plugin/{i}", "Plugin " + i, (Image?)null)).ToArray();
        bar.Layout(selection, new Size(800, 900));
        Check(bar.MainBounds.Width < 800 && bar.MainBounds.Height > 44, "many plugin buttons wrap within screen");
        bar.ButtonOrder = AnnotationBar.BuiltInButtons.Select(b => b.Id).ToArray();
        bar.PluginButtons = [("sniplite.screen-recorder/record", "Record", null)];
        var withNewRecorder = bar.OrderedButtons().ToArray();
        Check(Array.IndexOf(withNewRecorder, "sniplite.screen-recorder/record") < Array.IndexOf(withNewRecorder, "close"),
            "new recorder remains in the plugin group after a toolbar order was saved");
        var host = new PluginHostServices(new AppSettings(), (_, _) => { }) { PendingSelection = selection };
        Check(host.SelectRegionAsync(CancellationToken.None).Result == selection && host.PendingSelection is null, "F1 plugin invocation consumes existing region once");
    }

    private static void PluginHotkeyPreferences(PluginManager manager, PluginRecord plugin, string preferences)
    {
        var command = manager.Commands.Single();
        var title = command.Title.Get("zh-CN");
        var original = Keys.Control | Keys.Shift | Keys.F23;
        var replacement = Keys.Control | Keys.Shift | Keys.F24;
        manager.SetHotkey(command.Id, original);
        using var form = new PreferencesForm(new AppSettings { DisplayLanguage = "zh-CN" }, PreferencesForm.ControlTab, manager)
        { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        form.HotkeyAvailable = binding => binding != Keys.F22;
        form.Show();
        Application.DoEvents();

        FluentSettingRow Row(string label) => Descendants(form).OfType<FluentSettingRow>()
            .Single(row => row.Controls.OfType<Label>().Any(control => control.Text == label));
        Check(Row(title).Controls.OfType<HotkeyKeycaps>().Any(caps => caps.Text == HotkeyDefinitions.Format(original)), "existing plugin binding is shown in global shortcuts");
        Check(Row(title).Top > Row(UiText.T(HotkeyDefinitions.Items.Last().Label)).Top, "plugin shortcuts follow built-in rows");

        var processKey = typeof(HotkeyBox).GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        void Edit(string label, Keys binding, string? validationMessage = null)
        {
            Exception? error = null;
            form.BeginInvoke(() =>
            {
                var dialog = Application.OpenForms.Cast<Form>().Single(window => window.Text == label && Descendants(window).OfType<HotkeyBox>().Any());
                try
                {
                    var box = Descendants(dialog).OfType<HotkeyBox>().Single();
                    Check(dialog.Region is { } shape && !shape.IsVisible(0, 0)
                        && shape.IsVisible(dialog.ClientSize.Width / 2, dialog.ClientSize.Height / 2),
                        "the shortcut dialog uses a rounded window outline");
                    Check(Descendants(dialog).OfType<HotkeyKeycaps>().Single() == box && box.Focused,
                        "one focused keycap control displays and records the shortcut");
                    processKey.Invoke(box, new object[] { new Message(), binding });
                    Check(box.AccessibleName == HotkeyDefinitions.Format(binding == Keys.Delete ? Keys.None : binding),
                        "recorded or cleared shortcuts update the focused display");
                    Descendants(dialog).OfType<FluentButton>().Single(button => button.Text == UiText.T("确认")).PerformClick();
                    if (validationMessage is not null)
                    {
                        Check(dialog.DialogResult == DialogResult.None, "a conflicting shortcut leaves the editor open");
                        Check(Descendants(dialog).OfType<Label>().Any(status => status.Text == UiText.T(validationMessage)), "editor explains the shortcut conflict");
                    }
                    else Check(dialog.DialogResult == DialogResult.OK, "a valid shortcut closes the editor");
                }
                catch (Exception ex) { error = ex; }
                finally { if (dialog.DialogResult == DialogResult.None) dialog.Close(); }
            });
            Row(label).Controls.OfType<FluentButton>().Single().PerformClick();
            if (error is not null) throw new InvalidOperationException("Plugin shortcut editor failed.", error);
            Application.DoEvents();
        }

        Edit(title, Keys.F1, "与其他功能重复，请重新输入。");
        Edit(UiText.T("截屏"), original, "与其他功能重复，请重新输入。");
        Edit(title, Keys.F22, "组合键被占用或由系统保留，请重新输入。");
        Check(manager.Hotkey(command.Id) == original, "shortcut conflicts preserve the previous plugin binding");
        Edit(title, replacement);
        using (var reopened = new PluginManager(new FakeHost(), () => true, preferences))
            Check(reopened.Hotkey(command.Id) == replacement, "saving from preferences persists the plugin binding");
        Check(Row(title).Controls.OfType<HotkeyKeycaps>().Any(caps => caps.Text == HotkeyDefinitions.Format(replacement)), "saved plugin hotkey updates its settings row");
        Edit(title, Keys.Delete);
        Check(manager.Hotkey(command.Id) == Keys.None, "Delete clears the plugin shortcut");

        manager.SetEnabled(plugin, false);
        Application.DoEvents();
        Check(!Descendants(form).OfType<Label>().Any(label => label.Text == title), "disabling the plugin removes its shortcut row");
        manager.SetEnabled(plugin, true);
        Application.DoEvents();
        Check(Row(title).Controls.OfType<HotkeyKeycaps>().Any(caps => caps.Text == HotkeyDefinitions.Format(Keys.None)), "enabling the plugin adds its shortcut row");
    }

    private static void BundledScrollSmoke()
    {
        var directory = Path.Combine(Path.GetTempPath(), "SnipLite-BundledSmoke-" + Guid.NewGuid().ToString("N"));
        using var target = new ScrollDemo();
        var host = new PluginHostServices(new AppSettings(), (_, _) => { });
        using var manager = new PluginManager(host, () => true,
            Path.Combine(directory, "plugins.json"), Path.Combine(directory, "plugins"));
        manager.DiscoverBundled(Path.Combine(directory, "bundled"));
        var command = manager.Commands.Single(command => command.Id == BundledScrollPlugin.CaptureCommand);
        Check(manager.Records.Single().Loaded && manager.Records.Single().Bundled, "the host loads its embedded scrolling plugin");

        Exception? failure = null;
        var finished = false;
        var previewShown = false;
        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var timer = new System.Windows.Forms.Timer { Interval = 50 };
        var deadline = System.Diagnostics.Stopwatch.StartNew();
        timer.Tick += (_, _) =>
        {
            try
            {
                if (Application.OpenForms.OfType<PluginImagePreview>().FirstOrDefault() is { Visible: true } preview)
                {
                    previewShown = true;
                    timer.Stop();
                    preview.Close();
                }
                else if (!finished && Application.OpenForms.Cast<Form>()
                    .FirstOrDefault(form => form.GetType().Name == nameof(ScrollCaptureForm)) is { } capture
                    && capture.GetType().GetField("_finish", fields)?.GetValue(capture) is Button { Enabled: true } finish)
                {
                    finished = true;
                    finish.PerformClick();
                }
                else if (deadline.Elapsed > TimeSpan.FromSeconds(12))
                    throw new TimeoutException("The bundled plugin did not open the host image preview.");
            }
            catch (Exception error)
            {
                failure = error;
                timer.Stop();
                manager.Cancel();
            }
        };
        target.Shown += async (_, _) =>
        {
            try
            {
                var selection = target.RectangleToScreen(new Rectangle(40, 64, 360, 280));
                timer.Start();
                await manager.ExecuteFromSelectionAsync(command.Id, selection, host);
            }
            catch (Exception error) { failure = error; }
            finally { target.Close(); }
        };
        Application.Run(target);
        if (failure is not null) throw failure;
        Check(finished && previewShown, "the bundled plugin captures from a host selection and opens the host image preview");
    }

    private static void BundledPlugin()
    {
        var directory = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "bundled-checks", Guid.NewGuid().ToString("N"));
        var cache = Path.Combine(directory, "cache");
        var preferences = Path.Combine(directory, "plugins.json");
        var imports = Path.Combine(directory, "imports");
        var legacy = Path.Combine(imports, "old-scroll");
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "plugin.json"), """{"id":"SNIPLITE.SCROLL-CAPTURE","version":"0.1.0"}""");
        var host = new FakeHost();
        string extracted;
        using (var manager = new PluginManager(host, () => true, preferences))
        {
            manager.DiscoverBundled(cache);
            manager.Discover(imports);
            var bundled = manager.Records.Single();
            Check(bundled.Bundled && bundled.Loaded && bundled.Enabled && bundled.Icon is not null,
                "clean profile loads the bundled plugin, manifest and icon by default");
            Check(manager.Commands.Single().Id == BundledScrollPlugin.Id + "/capture",
                "legacy manual copy does not produce a second command or error row");
            extracted = bundled.Directory;
            Check(BundledScrollPlugin.Prepare(cache) == extracted, "valid extracted bundle is reused");
            manager.SetEnabled(bundled, false);
        }
        using (var manager = new PluginManager(host, () => true, preferences))
        {
            manager.DiscoverBundled(cache);
            manager.Discover(imports);
            Check(!manager.Records.Single().Enabled && manager.Commands.Count == 0, "bundled plugin honors previous opt-out on restart");
        }
        File.WriteAllText(Path.Combine(extracted, "plugin.json"), "{}");
        var repaired = BundledScrollPlugin.Prepare(cache);
        Check(repaired != extracted && PluginManifest.Read(Path.Combine(repaired, "plugin.json")).Id == BundledScrollPlugin.Id,
            "altered bundle cache is replaced by resources from the host");
    }

    private static void PluginPackageLifecycle()
    {
        var directory = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "updates-checks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var cache = Path.Combine(directory, "bundled");
        var plugins = Path.Combine(directory, "plugins");
        var settings = Path.Combine(directory, "plugins.json");
        var host = new FakeHost();
        PluginManager Open()
        {
            var manager = new PluginManager(host, () => true, settings, plugins);
            manager.DiscoverBundled(cache);
            manager.DiscoverInstalled();
            return manager;
        }
        string Package(string id, string version, string? entryType = null)
        {
            var path = Path.Combine(directory, $"{id}-{version}{(entryType is null ? "" : "-broken")}.snipplugin");
            using var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create);
            var original = PluginManifest.Read(Path.Combine(ScrollPluginDirectory(), "plugin.json"));
            original.Id = id;
            original.Version = version;
            if (entryType is not null) original.EntryType = entryType;
            using (var writer = new StreamWriter(zip.CreateEntry("plugin.json").Open()))
                writer.Write(System.Text.Json.JsonSerializer.Serialize(original));
            foreach (var name in new[] { original.EntryAssembly, "SnipLite.ScrollCapture.deps.json", original.Icon })
                System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(zip, Path.Combine(ScrollPluginDirectory(), name), name);
            return path;
        }

        var scrollId = BundledScrollPlugin.Id;
        var externalId = "fixtures.update";
        var binding = Keys.Control | Keys.Shift | Keys.F9;
        var update = Package(scrollId, "99.0.0");
        using (var manager = Open())
        {
            var builtIn = manager.Records.Single();
            try { manager.ImportPackage(Package(scrollId, builtIn.Manifest!.Version)); throw new Exception("Same version accepted."); }
            catch (IOException) { _checks++; }
            manager.SetHotkey(scrollId + "/capture", binding);
            manager.ImportPackage(update);
            Check(manager.HasPendingChanges && builtIn.Bundled && manager.Commands.Count == 1,
                "updates leave the active DLL and command in place until restart");
            try { manager.ImportPackage(Package(scrollId, "98.0.0")); throw new Exception("Downgrade of queued update accepted."); }
            catch (IOException) { _checks++; }
        }
        using (var manager = Open())
        {
            var active = manager.Records.Single();
            Check(active.Manifest!.Version == "99.0.0" && !active.Bundled && active.Enabled &&
                manager.Hotkey(scrollId + "/capture") == binding, "bundled update takes over once and inherits defaults and hotkey");
            manager.ImportPackage(Package(scrollId, "100.0.0", "Missing.EntryType"));
        }
        using (var manager = Open())
        {
            var active = manager.Records.Single();
            Check(active.Bundled && manager.Commands.Count == 1 && manager.CanRestoreBundled(active),
                "a broken update falls back to a usable bundled plugin and can be removed");
            manager.RestoreBundled(active);
            manager.ImportPackage(Package(externalId, "1.0.0"));
            var imported = manager.Records.Single(record => record.Manifest?.Id == externalId);
            Check(!imported.Enabled, "new third-party imports still require opt-in");
            manager.SetEnabled(imported, true);
            manager.SetHotkey(externalId + "/capture", binding);
            manager.ImportPackage(Package(externalId, "2.0.0"));
            Check(imported.Manifest!.Version == "1.0.0" && imported.RestartPending,
                "third-party update can be queued while its old DLL is loaded");
        }
        using (var manager = Open())
        {
            var active = manager.Records.Single(record => record.Manifest?.Id == externalId);
            Check(manager.Records.Single(record => record.IsScrollCapture).Bundled && active.Manifest!.Version == "2.0.0"
                && active.Enabled && manager.Hotkey(externalId + "/capture") == binding,
                "restart restores bundled version and loads updated third-party plugin with its settings");
            manager.Uninstall(active);
        }
        using (var manager = Open())
        {
            var bundled = manager.Records.Single();
            Check(bundled.Bundled && manager.Hotkey(externalId + "/capture") == binding,
                "uninstall removes the third-party entry while keeping preferences");
            Check(manager.CanUninstall(bundled) && !manager.CanRestoreBundled(bundled),
                "the bundled plugin has an uninstall action without a redundant restore action");
            manager.Uninstall(bundled);
            Check(!manager.CanUninstall(bundled) && manager.HasPendingChanges,
                "uninstall is staged once and shows a pending restart");
        }
        using (var manager = Open())
        {
            Check(manager.Records.Count == 0 && manager.Commands.Count == 0 &&
                manager.Hotkey(scrollId + "/capture") == binding, "bundled uninstall persists on startup and keeps the hotkey");
            manager.ImportPackage(update);
            var installed = manager.Records.Single();
            Check(!installed.Bundled && manager.CanRestoreBundled(installed),
                "the user can reinstall an independent package after removing the bundled plugin");
        }
        using (var manager = Open())
        {
            var installed = manager.Records.Single();
            Check(!installed.Bundled, "restarting after reinstall loads the independent version");
            manager.Uninstall(installed);
        }
        using (var manager = Open())
            Check(manager.Records.Count == 0 && manager.Commands.Count == 0,
                "uninstalling an independent long capture package leaves the plugin removed");
    }

    private static async Task LivePluginCatalog()
    {
        var entries = await PluginCatalog.FetchAsync(CancellationToken.None);
        var entry = entries.Single(plugin => plugin.Id == BundledScrollPlugin.Id);
        Check(entry.IsCompatible, "the published scrolling plugin supports this host");

        var root = Path.Combine(Path.GetTempPath(), "SnipLite-catalog-check-" + Guid.NewGuid().ToString("N"));
        var settings = Path.Combine(root, "plugins.json");
        var cache = Path.Combine(root, "bundled");
        var packages = Path.Combine(root, "packages");
        var commandId = entry.Id + "/capture";
        var shortcut = Keys.Control | Keys.Shift | Keys.F9;
        PluginManager Open()
        {
            var plugins = new PluginManager(new FakeHost(), () => true, settings, packages);
            plugins.DiscoverBundled(cache);
            plugins.DiscoverInstalled();
            return plugins;
        }

        try
        {
            var bundledManifest = PluginManifest.Read(Path.Combine(BundledScrollPlugin.Prepare(cache), "plugin.json"));
            if (Version.Parse(entry.Version) <= Version.Parse(bundledManifest.Version))
            {
                using (var plugins = Open())
                {
                    var bundled = plugins.Records.Single();
                    plugins.SetHotkey(commandId, shortcut);
                    plugins.Uninstall(bundled);
                }
                using (var plugins = Open())
                {
                    Check(plugins.Records.Count == 0, "the bundled plugin was removed");
                    await plugins.InstallFromCatalogAsync(entry, CancellationToken.None);
                }
                using (var plugins = Open())
                {
                    var installed = plugins.Records.Single();
                    Check(!installed.Bundled && installed.Manifest?.Version == entry.Version && plugins.Hotkey(commandId) == shortcut,
                        "the published package installs when the bundled version is already current");
                    plugins.SetEnabled(installed, true);
                    Check(installed.Loaded && plugins.Commands.Any(command => command.Id == commandId), "the published package loads and registers its command");
                }
                Console.WriteLine($"Verified live catalog and plugin release {entry.Version}.");
                return;
            }

            using (var plugins = Open())
            {
                var bundled = plugins.Records.Single();
                Check(bundled.Bundled && bundled.Loaded, "the trial starts from the offline bundled plugin");
                plugins.SetHotkey(commandId, shortcut);
                plugins.SetEnabled(bundled, false);
                await plugins.InstallFromCatalogAsync(entry, CancellationToken.None);
                Check(bundled.PendingVersion == entry.Version && bundled.RestartPending, "the published update is staged until restart");
            }
            using (var plugins = Open())
            {
                var updated = plugins.Records.Single();
                Check(!updated.Bundled && updated.Manifest?.Version == entry.Version &&
                    !updated.Enabled && plugins.Hotkey(commandId) == shortcut, "update preserves the disabled setting and shortcut");
                plugins.SetEnabled(updated, true);
                Check(updated.Loaded && plugins.Commands.Any(command => command.Id == commandId), "the independent package loads and registers its command");
                plugins.RestoreBundled(updated);
            }
            using (var plugins = Open())
                Check(plugins.Records.Single() is { Bundled: true, Loaded: true } && plugins.Hotkey(commandId) == shortcut,
                    "the offline version is restored with the saved shortcut");
            Console.WriteLine($"Verified live catalog and plugin release {entry.Version}.");
        }
        finally
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            try { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Could not delete temporary catalog test files: {root}. {ex.Message}");
            }
        }
    }

    private static async Task InstallerChecks()
    {
        var temporary = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "installer-checks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        try
        {
            var package = Path.Combine(temporary, "scroll.snipplugin");
            System.IO.Compression.ZipFile.CreateFromDirectory(ScrollPluginDirectory(), package);
            var installedRoot = Path.Combine(temporary, "installed");
            using var manager = new PluginManager(new FakeHost(), () => true, Path.Combine(temporary, "settings.json"));
            manager.Discover(installedRoot); Check(manager.Records.Count == 0, "clean application has no scrolling plugin installed");
            var folder = PluginInstaller.Import(package, installedRoot);
            Check(File.Exists(Path.Combine(folder, "SnipLite.ScrollCapture.dll")), "ZIP installs separate scrolling DLL");
            manager.Discover(installedRoot); manager.Discover(installedRoot);
            Check(manager.Records.Count == 1 && manager.Commands.Count == 0, "import appears once and never enables code automatically");
            manager.SetEnabled(manager.Records.Single(), true);
            Check(manager.Commands.Count == 1, "imported plugin enables without restart");
            manager.SetEnabled(manager.Records.Single(), false);
            Check(manager.Commands.Count == 0, "plugin disable immediately removes commands");
            try { PluginInstaller.Import(package, installedRoot); throw new Exception("Duplicate package overwritten."); }
            catch (IOException) { _checks++; }
            Check(!Directory.GetDirectories(installedRoot, ".install-*").Any(), "duplicate import cleans staging folder");
            void RejectPackage(string name, params string[] entries)
            {
                var zipPath = Path.Combine(temporary, name + ".zip");
                using (var zip = System.IO.Compression.ZipFile.Open(zipPath, System.IO.Compression.ZipArchiveMode.Create))
                    foreach (var entry in entries) { using var writer = new StreamWriter(zip.CreateEntry(entry).Open()); writer.Write("invalid"); }
                try { PluginInstaller.Import(zipPath, installedRoot); throw new Exception("Invalid package accepted: " + name); }
                catch (InvalidDataException) { _checks++; }
                Check(!Directory.GetDirectories(installedRoot, ".install-*").Any(), "rejected package leaves no staging: " + name);
            }
            RejectPackage("traversal", "../outside.txt"); RejectPackage("absolute", "C:/outside.txt");
            RejectPackage("duplicate", "a.txt", "A.txt"); RejectPackage("missing-manifest", "readme.txt");
            RejectPackage("multiple-manifests", "one/plugin.json", "two/plugin.json");
            Check(!File.Exists(Path.Combine(temporary, "outside.txt")), "ZIP traversal writes nothing outside staging");
            using (var client = new HttpClient(new PackageHandler(File.ReadAllBytes(package))))
            {
                var downloadRoot = Path.Combine(temporary, "downloaded");
                var downloaded = await PluginInstaller.DownloadAsync(new Uri("https://plugins.example/test.snipplugin"), downloadRoot, CancellationToken.None, client);
                Check(File.Exists(Path.Combine(downloaded, "plugin.json")), "HTTPS response downloads and installs through shared importer");
                var manifest = PluginManifest.Read(Path.Combine(downloaded, "plugin.json"));
                var release = new CatalogPlugin(manifest.Id, manifest.Name, "", "Test", "Test package", "", manifest.Version,
                    manifest.ApiVersion, manifest.MinHostVersion, manifest.Architecture, new Uri("https://plugins.example/test.snipplugin"),
                    Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(package))));
                var catalogRoot = Path.Combine(temporary, "catalog-download");
                using var catalogManager = new PluginManager(new FakeHost(), () => true, Path.Combine(temporary, "catalog.json"), catalogRoot);
                try { await catalogManager.InstallFromCatalogAsync(release with { Sha256 = new string('0', 64) }, CancellationToken.None, client); throw new Exception("Wrong digest accepted."); }
                catch (InvalidDataException) { _checks++; }
                try { await catalogManager.InstallFromCatalogAsync(release with { Id = "checks.different" }, CancellationToken.None, client); throw new Exception("Wrong plugin identity accepted."); }
                catch (InvalidDataException) { _checks++; }
                Check(catalogManager.Records.Count == 0, "rejected catalog packages do not register plugins");
                await catalogManager.InstallFromCatalogAsync(release, CancellationToken.None, client);
                Check(catalogManager.Records.Single().Manifest?.Id == manifest.Id, "a matching catalog package is installed");
                try { await PluginInstaller.DownloadAsync(new Uri("http://plugins.example/test.zip"), downloadRoot, CancellationToken.None, client); throw new Exception("Insecure URL accepted."); }
                catch (ArgumentException) { _checks++; }
                using var canceled = new CancellationTokenSource(); canceled.Cancel();
                try { await PluginInstaller.DownloadAsync(new Uri("https://plugins.example/test.zip"), Path.Combine(temporary, "canceled"), canceled.Token, client); throw new Exception("Cancellation ignored."); }
                catch (OperationCanceledException) { _checks++; }
                Check(!Directory.Exists(Path.Combine(temporary, "canceled")), "canceled download installs no plugin");
            }
        }
        finally
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            try { Directory.Delete(temporary, true); } catch (IOException) { }
        }
    }

    private sealed class PackageHandler(byte[] package) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            { RequestMessage = request, Content = new ByteArrayContent(package) });
        }
    }

    private static void AssertPixels(Bitmap actual, Bitmap source, int height)
    {
        Check(actual.Size == new Size(source.Width, height), "stitched dimensions");
        for (var y = 0; y < height; y++)
        for (var x = 0; x < source.Width; x++)
            if (actual.GetPixel(x, y) != source.GetPixel(x, y)) throw new Exception($"Stitch differs at {x},{y}.");
        _checks++;
    }

    private static async Task Plugins()
    {
        var rootInfo = new DirectoryInfo(AppContext.BaseDirectory);
        while (rootInfo is not null && !File.Exists(Path.Combine(rootInfo.FullName, "SnipLite.slnx"))) rootInfo = rootInfo.Parent;
        var root = rootInfo?.FullName ?? throw new DirectoryNotFoundException("Run checks from the source checkout.");
        var fixtureOutput = Path.Combine(root, "validation/PluginFixture/bin/Release/net10.0-windows");
        var temporary = Path.Combine(root, ".local/plugin-checks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        try
        {
            var plugins = Path.Combine(temporary, "plugins"); Directory.CreateDirectory(plugins);
            string Fixture(string folder, string id, string type = "PluginFixture.FixturePlugin", int api = 1, string min = "0.3.14", string entry = "PluginFixture.dll", string arch = "any")
            {
                var directory = Path.Combine(plugins, folder); Directory.CreateDirectory(directory);
                foreach (var file in Directory.GetFiles(fixtureOutput)) File.Copy(file, Path.Combine(directory, Path.GetFileName(file)), true);
                File.WriteAllText(Path.Combine(directory, "plugin.json"), JsonSerializer.Serialize(new
                { id, name = folder, version = "1.0.0", apiVersion = api, minHostVersion = min, entryAssembly = entry, entryType = type, architecture = arch }));
                return directory;
            }
            Fixture("a-fixture", "checks.fixture");
            var preferences = Path.Combine(temporary, "preferences.json"); var host = new FakeHost();
            using (var manager = new PluginManager(host, () => true, preferences))
            {
                manager.Discover(plugins);
                Check(manager.Commands.Count == 0 && !manager.Records[0].Enabled, "external plugins default disabled");
                Check(manager.Records[0].Icon is null, "existing iconless plugin remains compatible");
                manager.SetEnabled(manager.Records[0], true);
            }
            using (var manager = new PluginManager(host, () => true, preferences))
            {
                manager.Discover(plugins);
                Check(manager.Commands.Count == 5 && manager.Records[0].Loaded, "shared SDK identity and all four extension types load");
                await manager.ExecuteAsync("checks.fixture/ping");
                Check(host.Messages.Contains("fixture-private-dependency"), "private dependency resolves");
                await manager.ExecuteAsync("checks.fixture/capture");
                await manager.ExecuteAsync("checks.fixture/process");
                await manager.ExecuteAsync("checks.fixture/export");
                Check(host.Previews == 2 && host.Messages.Contains("fixture-export:64"), "capture processor and output adapters execute");
                manager.SetHotkey("checks.fixture/ping", Keys.Control | Keys.Alt | Keys.F10);
                Check(manager.Hotkey("checks.fixture/ping") == (Keys.Control | Keys.Alt | Keys.F10), "shortcut persists");
                var hold = manager.ExecuteAsync("checks.fixture/hold");
                Check(manager.IsRunning && !manager.WhenIdle.IsCompleted, "execution lifetime tracked");
                var count = host.Messages.Count; await manager.ExecuteAsync("checks.fixture/ping");
                Check(count == host.Messages.Count, "overlapping commands refused");
                manager.Cancel(); await hold;
                Check(!manager.IsRunning && manager.WhenIdle.IsCompleted, "command cancellation completes");
                var disabledTask = manager.ExecuteAsync("checks.fixture/hold");
                manager.SetEnabled(manager.Records.Single(), false);
                await disabledTask;
                Check(!manager.IsRunning && manager.Commands.Count == 0 && manager.Processors.Count == 0 && manager.Outputs.Count == 0, "disable cancels activity and removes all extension types immediately");
                manager.SetEnabled(manager.Records.Single(), true);
                Check(manager.Commands.Count == 5, "reenable restores contributions without duplicate registration");
                manager.Dispose(); Check(manager.Commands.Count == 0 && manager.Processors.Count == 0, "registrations released on disposal");
            }
            Fixture("b-duplicate", "checks.fixture");
            Fixture("c-broken", "checks.broken", "PluginFixture.BrokenPlugin");
            Fixture("d-api", "checks.api", api: 99);
            Fixture("e-version", "checks.future", min: "99.0.0");
            Fixture("f-path", "checks.path", entry: "../PluginFixture.dll");
            Fixture("g-arch", "checks.arch", arch: "not-a-platform");
            using (var manager = new PluginManager(host, () => true, Path.Combine(temporary, "fresh.json")))
            {
                manager.Discover(plugins);
                foreach (var record in manager.Records.Where(r => r.Error.Length == 0).ToArray())
                { try { manager.SetEnabled(record, true); } catch (Exception ex) { record.Error = ex.GetBaseException().Message; } }
                Check(manager.Commands.Count == 5, "failed initialization rolls back commands");
                Check(manager.Records.Count(r => r.Error.Length > 0) == 6, "duplicates invalid API version path and architecture isolated");
                Check(manager.Records.Any(r => r.Error.Contains("fixture-initialization-failed")), "initialization error reported");
            }
            using var official = new PluginManager(host, () => true, Path.Combine(temporary, "official.json"));
            official.Discover(ScrollPluginRoot());
            official.SetEnabled(official.Records.Single(), true);
            Check(official.Commands.Any(c => c.Id == "sniplite.scroll-capture/capture"), "separately distributed official plugin loads independently");
            Check(official.Commands.Single().Icon is not null && ReferenceEquals(official.Commands.Single().Icon, official.Records.Single().Icon), "registered command uses plugin-supplied artwork");
        }
        finally
        {
            // Windows may retain mapped plugin DLLs until the collectible context is collected.
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            try { Directory.Delete(temporary, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private sealed class FakeHost : IPluginHost
    {
        public string Language => "en-US";
        public List<string> Messages { get; } = new();
        public int Previews;
        public Rectangle Selection = new(0, 0, 64, 100);
        public Action<Form>? OnStyleWindow;
        public Bitmap CaptureRegion(Rectangle bounds) => new(bounds.Width, bounds.Height);
        public Task<Rectangle?> SelectRegionAsync(CancellationToken token) => Task.FromResult<Rectangle?>(Selection);
        public Task<PluginImage?> SelectImageAsync(CancellationToken token) => Task.FromResult<PluginImage?>(new(new Bitmap(64, 100)));
        public Task PreviewImageAsync(PluginImage image, CancellationToken token) { Previews++; return Task.CompletedTask; }
        public void StyleWindow(Form form) => OnStyleWindow?.Invoke(form);
        public void Log(string message, Exception? exception = null) { Messages.Add(message); }
    }
}

internal sealed class ScrollDemo : Form
{
    private readonly PluginManager _manager;
    private readonly Bitmap _document = new(900, 7000);
    public ScrollDemo()
    {
        Text = "SnipLite — 自动长截图测试（半屏加速版）";
        StartPosition = FormStartPosition.Manual; Location = new Point(100, 100); ClientSize = new Size(980, 850);
        using (var g = Graphics.FromImage(_document))
        {
            g.Clear(Color.White);
            using var font = new Font("Segoe UI", 16);
            for (var row = 0; row < 140; row++)
            {
                using var background = new SolidBrush(row % 2 == 0 ? Color.FromArgb(240, 245, 252) : Color.White);
                g.FillRectangle(background, 0, row * 50, 900, 50);
                g.DrawString($"Row {row:000} — scrolling screenshot test — value {row * row + 7919}", font, Brushes.Black, 15, row * 50 + 10);
                using var marker = new SolidBrush(Color.FromArgb((row * 43) % 255, (row * 71) % 255, (row * 23) % 255));
                g.FillRectangle(marker, 780, row * 50 + 5, 85, 40);
            }
        }
        var view = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var picture = new PictureBox { Image = _document, Size = _document.Size };
        view.Controls.Add(picture);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 55 };
        var start = new Button { Text = "Start scroll capture", Width = 180, Height = 40 };
        var manage = new Button { Text = "Plugin manager", Width = 160, Height = 40 };
        top.Controls.AddRange(new Control[] { start, manage });
        Controls.Add(view); Controls.Add(top);
        var host = new PluginHostServices(new AppSettings { ShowToast = false, AutoSave = false, HistoryImageLimit = 0 }, (image, _) => Services.CopyImage(image.Image, true));
        _manager = new PluginManager(host, () => true, Path.Combine(AppContext.BaseDirectory, "demo-plugins.json")); host.Manager = _manager;
        _manager.Discover(Program.ScrollPluginRoot());
        _manager.SetEnabled(_manager.Records.Single(), true);
        start.Click += async (_, _) =>
        {
            if (_manager.IsRunning) return;
            view.AutoScrollPosition = Point.Empty; view.Refresh();
            await _manager.ExecuteAsync("sniplite.scroll-capture/capture");
        };
        manage.Click += (_, _) => new PreferencesForm(new AppSettings(), PreferencesForm.PluginsTab, _manager).Show(this);
        FormClosed += (_, _) => { _manager.Dispose(); picture.Image = null; _document.Dispose(); };
    }
}
