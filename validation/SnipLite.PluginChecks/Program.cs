using System.Drawing.Imaging;
using System.Text.Json;
using SnipLite;
using SnipLite.Plugins;
using SnipLite.Plugin.Abstractions;
using SnipLite.ScrollCapture;

namespace SnipLiteChecks;

internal static partial class Program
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
        if (args is ["--worker-probe", var mode, var pipeName]) return WorkerProbe(mode, pipeName);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); AppTheme.Refresh();
        if (args.Length is 2 or 3 && args[0] == "--recorder-package")
            return RecorderIntegration.Run(Path.GetFullPath(args[1]), args.Length == 3 ? Path.GetFullPath(args[2]) : null);
        if (args is ["--recorder-benchmark", var recorderPackage]) return RecorderIntegration.Run(Path.GetFullPath(recorderPackage), benchmark: true);
        if (args.Contains("--demo")) { Application.Run(new ScrollDemo()); return 0; }
        try
        {
            if (args is ["--catalog-package", var catalogPath, var packagePath, ..] && args.Length <= 4)
            {
                VerifyCatalogPackage(catalogPath, packagePath, args.ElementAtOrDefault(3)).GetAwaiter().GetResult();
                return 0;
            }
            if (args is ["--preferences-screenshots", var directory])
            {
                PreferencesScreenshots(directory);
                Console.WriteLine($"PASS: {_checks} preferences screenshot checks.");
                return 0;
            }
            if (args.Contains("--mouse-settings"))
            {
                MouseSettings();
                Console.WriteLine($"PASS: {_checks} mouse settings checks.");
                return 0;
            }
            if (args.Contains("--image-actions"))
            {
                ImageActions();
                Console.WriteLine($"PASS: {_checks} image action checks.");
                return 0;
            }
            if (args.Contains("--image-editor"))
            {
                ScrollTargetRecovery();
                PreviewUi();
                PreviewForeground();
                PreviewEditing();
                ViewerRendering();
                CropEditing();
                PreviewRecognition();
                PreviewTranslation();
                OpenWithSettings();
                OpenImageFiles();
                ViewerColors();
                PluginDownloadDialog();
                Console.WriteLine($"PASS: {_checks} image editor and manual finish checks.");
                return 0;
            }
            if (args.Contains("--notifications"))
            {
                NotificationChecks(args.Contains("--render"));
                Console.WriteLine($"PASS: {_checks} notification and menu checks.");
                return 0;
            }
            if (args.Contains("--shortcut-hints"))
            {
                CheckShortcutHints(args.Contains("--render"));
                Console.WriteLine($"PASS: {_checks} shortcut hint checks.");
                return 0;
            }
            if (args.Contains("--settings-transfer"))
            {
                SettingsTransfer();
                Console.WriteLine($"PASS: {_checks} configuration transfer checks.");
                return 0;
            }
            if (args.Contains("--recovery"))
            {
                ScrollFinishRecovery();
                SettingsRecovery();
                Console.WriteLine($"PASS: {_checks} recovery checks.");
                return 0;
            }
            if (args.Contains("--scroll-progress"))
            {
                ScrollTargetRecovery();
                BidirectionalScroll();
                ProgressPreviewPaint();
                ScrollReviewSession();
                LongReviewDrag();
                Console.WriteLine($"PASS: {_checks} scrolling preview checks.");
                return 0;
            }
            if (args.Contains("--viewer-rendering"))
            {
                ViewerRendering();
                Console.WriteLine($"PASS: {_checks} viewer rendering checks.");
                return 0;
            }
            if (args.Contains("--viewer-performance"))
            {
                ViewerPerformance();
                return 0;
            }
            if (args.Contains("--viewer-colors"))
            {
                ViewerColors();
                Console.WriteLine($"PASS: {_checks} viewer color checks.");
                return 0;
            }
            if (args is ["--ocr-models", var package])
            {
                OcrModelChecks(package);
                Console.WriteLine($"PASS: {_checks} OCR model checks.");
                return 0;
            }
            if (args.Contains("--memory-lifetime"))
            {
                MemoryLifetime();
                Console.WriteLine($"PASS: {_checks} memory lifetime checks.");
                return 0;
            }
            if (args.Contains("--capture-colors"))
            {
                CaptureColors();
                Console.WriteLine($"PASS: {_checks} screen capture color checks.");
                return 0;
            }
            if (args.Contains("--image-plugins"))
            {
                Plugins().GetAwaiter().GetResult();
                Console.WriteLine($"PASS: {_checks} plugin and image toolbar checks.");
                return 0;
            }
            if (args.Contains("--plugin-lifecycle"))
            {
                BundledPlugin();
                PluginPackageLifecycle();
                Console.WriteLine($"PASS: {_checks} bundled plugin and package checks.");
                return 0;
            }
            if (args.Contains("--bundled-scroll-smoke"))
            {
                BundledScrollSmoke(args.Contains("--preview-hotkey"));
                Console.WriteLine($"PASS: {_checks} bundled scroll capture checks.");
                return 0;
            }
            if (args.Contains("--ui-gallery"))
            {
                Application.Run(new UiGallery());
                return 0;
            }
            if (args.Contains("--window-taskbar"))
            {
                WindowTaskbar();
                Console.WriteLine($"PASS: {_checks} taskbar checks.");
                return 0;
            }
            if (args is ["--ai-local", var address, var model])
            {
                Check(AiProvider.IsLocal(address), "local validation requires loopback");
                LocalAiChecks(address, model).GetAwaiter().GetResult();
                return 0;
            }
            if (args.Contains("--translation-cache"))
            {
                TranslationCacheChecks(args.Contains("--warm-lifetime"));
                LargeTranslationChecks();
                Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "preview-ui-checks"));
                PreviewTranslation();
                Console.WriteLine($"PASS: {_checks} offline translation cache and large-page checks.");
                return 0;
            }
            if (args.Contains("--ai-providers"))
            {
                AiProviderChecks();
                Console.WriteLine($"PASS: {_checks} AI provider checks.");
                return 0;
            }
            if (args.Contains("--deepseek"))
            {
                DeepSeekChecks();
                Console.WriteLine($"PASS: {_checks} DeepSeek checks.");
                return 0;
            }
            if (args.Contains("--snip-actions"))
            {
                SnipActions();
                Console.WriteLine($"PASS: {_checks} snip action checks.");
                return 0;
            }
            if (args.Contains("--settings-icons"))
            {
                SettingsIcons();
                Console.WriteLine($"PASS: {_checks} settings icon checks.");
                return 0;
            }
            if (args.Contains("--settings-ui"))
            {
                SettingsUi();
                Console.WriteLine($"PASS: {_checks} settings UI checks.");
                return 0;
            }
            if (args.Contains("--window-ui"))
            {
                WindowUi(args.Contains("--window-frames"));
                Console.WriteLine($"PASS: {_checks} window checks.");
                return 0;
            }
            if (args.Contains("--popup-ui"))
            {
                PopupUi();
                Console.WriteLine($"PASS: {_checks} popup checks.");
                return 0;
            }
            if (args.Contains("--step-ui"))
            {
                StepUi();
                Console.WriteLine($"PASS: {_checks} step UI checks.");
                return 0;
            }
            if (args.Contains("--tray-shell"))
            {
                CheckLiveTrayIcon();
                Console.WriteLine($"PASS: {_checks} live shell checks.");
                return 0;
            }
            if (args.Contains("--tray-menu"))
            {
                CheckTrayRegistration();
                CheckTrayStartup();
                CheckTrayMenu();
                CheckResidentCore();
                Console.WriteLine($"PASS: {_checks} tray menu checks.");
                return 0;
            }
            if (args.Contains("--toolbar-pixels"))
            {
                ToolbarDragPixels();
                Console.WriteLine($"PASS: {_checks} toolbar pixel checks.");
                return 0;
            }
            if (args.Contains("--issue-flow"))
            {
                IssueFlow();
                Console.WriteLine($"PASS: {_checks} issue flow checks.");
                return 0;
            }
            if (args.Contains("--hotkey-conflicts"))
            {
                HotkeyConflicts();
                Console.WriteLine($"PASS: {_checks} global hotkey checks.");
                return 0;
            }
            if (args.Contains("--hotkey-dialog"))
            {
                HotkeyDialog();
                Console.WriteLine($"PASS: {_checks} hotkey dialog checks.");
                return 0;
            }
            if (args.Contains("--text-marker"))
            {
                TextMarkerChecks();
                Console.WriteLine($"PASS: {_checks} text marker checks.");
                return 0;
            }
            if (args.Contains("--stroke-sampling"))
            {
                StrokeSampling();
                Console.WriteLine($"PASS: {_checks} freehand stroke checks.");
                return 0;
            }
            if (args.Contains("--ime"))
            {
                ImePositioning();
                Console.WriteLine($"PASS: {_checks} IME positioning checks.");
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
            if (args.Contains("--annotation-flow"))
            {
                AnnotationFlow();
                Console.WriteLine($"PASS: {_checks} annotation workflow checks.");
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
            if (args.Contains("--history"))
            {
                HistoryChecks();
                Console.WriteLine($"PASS: {_checks} history checks.");
                return 0;
            }
            if (args.Contains("--menu-corners"))
            {
                MenuCorners();
                Console.WriteLine($"PASS: {_checks} cascading menu checks.");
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
            if (args.Contains("--start-menu-capture"))
            {
                ShellPanelCapture(ShellPanelKind.Start);
                Console.WriteLine($"PASS: {_checks} Start menu capture checks.");
                return 0;
            }
            if (args is ["--shell-panel-capture", var panel])
            {
                var key = panel == "tray" ? Keys.None : Enum.Parse<Keys>(panel);
                ShellPanelCapture(key switch
                {
                    Keys.A => ShellPanelKind.QuickSettings,
                    Keys.N => ShellPanelKind.Notifications,
                    Keys.S => ShellPanelKind.Search,
                    Keys.None => ShellPanelKind.TrayOverflow,
                    _ => throw new ArgumentException("Expected A, N, S or tray")
                }, key);
                Console.WriteLine($"PASS: {_checks} shell panel ({panel}) capture checks.");
                return 0;
            }
            if (args.Contains("--magnifier-motion"))
            {
                MagnifierScreenEdges();
                MagnifierGuides();
                CaptureCrosshairFlow();
                CaptureToolbarExpansion();
                MagnifierFollowsPointerOverChild();
                Console.WriteLine($"PASS: {_checks} magnifier checks.");
                return 0;
            }
            if (args.Contains("--capture-badge"))
            {
                CaptureShortcutHint();
                CaptureHoverPaintDamage();
                CaptureHoverSizeBadge();
                Console.WriteLine($"PASS: {_checks} hover badge checks.");
                return 0;
            }
            if (args.Contains("--smart-selection"))
            {
                ShellPanelGeometry();
                CaptureAutomationCachesSiblingBounds();
                Console.WriteLine($"PASS: {_checks} smart selection checks.");
                return 0;
            }
            if (args.Contains("--ui-motion"))
            {
                CaptureFrameDeadlines();
                CaptureShortcutHint();
                CaptureHoverPaintDamage();
                CaptureHoverSizeBadge();
                MagnifierScreenEdges();
                MagnifierGuides();
                CaptureToolbarExpansion();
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
            if (args.Contains("--pin-text"))
            {
                ClipboardTextPins();
                Console.WriteLine($"PASS: {_checks} clipboard text pin checks.");
                return 0;
            }
            if (args.Contains("--pin-controls"))
            {
                PinControlChecks();
                Console.WriteLine($"PASS: {_checks} pin controls and capture size checks.");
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
            ImageActions();
            ScrollFinishRecovery();
            SettingsRecovery();
            SettingsTransfer();
            ScrollModePreference();
            ScrollTargetRecovery();
            ScrollUi();
            BidirectionalScroll();
            ProgressPreviewPaint();
            PreviewUi();
            PreviewForeground();
            TextCaret();
            StrokeSampling();
            ImePositioning();
            TextAnnotationResize();
            TextAnnotationHandles();
            MouseSettings();
            PreferencesIntegration();
            IssueFlow();
            HotkeyDialog();
            PreferencesNavigation();
            AnnotationFlow();
            CaptureKeyboard();
            ClipboardTextPins();
            PinDesktopChecks();
            TranslationPanelCorners();
            MenuCorners();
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
        InteractiveResize();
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
        foreach (var (dark, contrast) in new[] { (false, false), (true, false), (false, true) })
        {
            using var theme = AppTheme.Override(dark, highContrast: contrast);
            foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f }) SwatchStates(scale);
        }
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

    private static void SwatchStates(float scale)
    {
        var bar = new AnnotationBar { Scale = scale, Tool = ToolKind.Rectangle };
        bar.Layout(new Rectangle(20, 20, 500, 250), new Size(1920, 1080));
        var bounds = bar.OptionsBounds;
        Bitmap Render(Color selected, string? hover = null)
        {
            bar.Color = selected;
            bar.HoveredItem = hover;
            var frame = new Bitmap(bounds.Width, bounds.Height);
            using var g = Graphics.FromImage(frame);
            g.TranslateTransform(-bounds.X, -bounds.Y);
            bar.Render(g);
            return frame;
        }
        using var normal = Render(Color.Magenta);
        foreach (var index in new[] { 0, 11 })
        {
            var id = "color" + index;
            var tile = bar.ItemBounds(id);
            tile.Offset(-bounds.X, -bounds.Y);
            var color = AnnotationBar.Palette[index];
            using var selected = Render(color);
            using var hovered = Render(color, id);
            var center = Rectangle.Inflate(tile, -(int)(4 * scale), -(int)(4 * scale));
            var outline = 0;
            var stable = true;
            for (var y = tile.Top; y < tile.Bottom; y++)
            for (var x = tile.Left; x < tile.Right; x++)
            {
                var pixel = selected.GetPixel(x, y);
                stable &= pixel == hovered.GetPixel(x, y);
                if (center.Contains(x, y)) stable &= pixel == normal.GetPixel(x, y);
                else if (pixel != normal.GetPixel(x, y)) outline++;
            }
            Check(stable, $"selection leaves the center clear and stays stable on hover for {id} at {scale:P0}");
            Check(outline > 0, $"the selected swatch has a persistent outline at {scale:P0}");
        }

        bar.Tool = ToolKind.Marker;
        bar.Layout(new Rectangle(20, 20, 500, 250), new Size(1920, 1080));
        bounds = bar.OptionsBounds;
        var current = bar.ItemBounds("colorcur");
        current.Offset(-bounds.X, -bounds.Y);
        using var marker = Render(Color.Black);
        var x1 = current.Left + (int)(6 * scale);
        var x2 = current.Left + (int)(11 * scale);
        var row = current.Top + (int)(6 * scale);
        var first = marker.GetPixel(x1, row).R;
        var second = marker.GetPixel(x2, row).R;
        Check(first > 0 && second > 0 && Math.Abs(first - second) > 10,
            $"the marker preview shows transparency over alternating cells at {scale:P0}");
    }

    private static void RecognitionContrast()
    {
        ThemeContrastChecks();
        OcrSelectionHighlight();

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

    private static void OcrSelectionHighlight()
    {
        var screen = new Rectangle(0, 0, 120, 80);
        using var capture = new CaptureForm(screen, CaptureMode.Ocr,
            new AppSettings { DetectWindows = false, DetectElements = false });
        var document = OcrDocument.FromCharacters([
            new("选", new RectangleF(10, 5, 20.5f, 20), ""),
            new("中", new RectangleF(30.5f, 5, 20, 20), ""),
            new("区", new RectangleF(10, 25, 20, 20), Environment.NewLine),
            new("域", new RectangleF(70, 25, 20, 20), "")
        ]);
        var type = typeof(CaptureForm);
        type.GetField("_ocrMode", CaptureMembers)!.SetValue(capture, true);
        type.GetField("_ocrDocument", CaptureMembers)!.SetValue(capture, document);
        type.GetField("_ocrCrop", CaptureMembers)!.SetValue(capture, new Rectangle(5, 5, 100, 60));
        using var image = new Bitmap(screen.Width, screen.Height);
        using var graphics = Graphics.FromImage(image);
        void Draw(int anchor, int end)
        {
            graphics.Clear(Color.White);
            type.GetField("_ocrAnchor", CaptureMembers)!.SetValue(capture, anchor);
            type.GetField("_ocrEnd", CaptureMembers)!.SetValue(capture, end);
            type.GetMethod("DrawOcrSelection", CaptureMembers)!.Invoke(capture, [graphics]);
        }

        Draw(0, 3);
        var tint = image.GetPixel(20, 20);
        Check(Enumerable.Range(15, 40).All(x => image.GetPixel(x, 20) == tint),
            "adjacent OCR characters share one uniform highlight across fractional boundaries");
        Check(tint.R >= 210 && tint.B > tint.R, "OCR selection has a light blue tint on white");
        Check(image.GetPixel(20, 30) == tint && image.GetPixel(20, 40) == tint,
            "overlapping OCR rows receive the highlight only once");
        Check(image.GetPixel(55, 40).ToArgb() == Color.White.ToArgb(),
            "separated OCR runs leave the space between them clear");
        Draw(1, 0);
        Check(image.GetPixel(35, 20) == tint && image.GetPixel(20, 40).ToArgb() == Color.White.ToArgb(),
            "reverse selection highlights only the requested characters");
        Draw(-1, -1);
        Check(image.GetPixel(20, 20).ToArgb() == Color.White.ToArgb() && image.GetPixel(20, 30) != tint,
            "clearing OCR selection removes the highlight");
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

    private static void ViewerColors()
    {
        using var source = new Bitmap(257, 193, PixelFormat.Format32bppArgb);
        var dark = Color.FromArgb(13, 11, 12);
        using (var graphics = Graphics.FromImage(source)) graphics.Clear(dark);
        var folder = Path.Combine(AppContext.BaseDirectory, "pixel-tests");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "dark.png");
        source.Save(path, ImageFormat.Png);
        using var input = new PluginImage(ImageOpen.Load(path));
        using var store = new ScrollImageStore(input.Image);
        Check(store.Append(input.Image, new FrameSample(input.Image), 71), "create dark scrolling sample");
        using var combined = store.Build();
        using var viewer = new ZoomImageViewport { Size = new Size(390, 362) };
        foreach (var image in new[] { input.Image, combined })
        {
            viewer.SetImage(image);
            foreach (var scale in new[] { 1, .99, .8, .5, .32, .17, 1.2, 2.4 })
            {
                viewer.SetZoom(scale);
                var frame = Rectangle.Intersect(viewer.ImageBounds, viewer.ClientRectangle);
                using var rendered = new Bitmap(viewer.Width, viewer.Height);
                // A white target makes GDI+ pixels dropped by GetHdc visible as white specks.
                using (var clear = Graphics.FromImage(rendered)) clear.Clear(Color.White);
                viewer.DrawToBitmap(rendered, viewer.ClientRectangle);
                var worst = 0;
                for (var y = frame.Top; y < frame.Bottom; y++)
                for (var x = frame.Left; x < frame.Right; x++)
                {
                    var pixel = rendered.GetPixel(x, y);
                    worst = Math.Max(worst, Math.Max(Math.Abs(pixel.R - dark.R),
                        Math.Max(Math.Abs(pixel.G - dark.G), Math.Abs(pixel.B - dark.B))));
                }
                Check(frame.Width > 0 && frame.Height > 0 && worst <= 2,
                    $"dark preview is uniform through the outermost pixels at {scale}, largest channel delta {worst}");
            }
        }

        // Real highlights, near-black pixels and intentional alpha must survive every output path.
        Color[] samples = [Color.White, Color.Black, dark, Color.FromArgb(14, 11, 12), Color.FromArgb(128, 26, 22, 24)];
        for (var x = 0; x < samples.Length; x++) source.SetPixel(20 + x, 20, samples[x]);
        var mixed = Path.Combine(folder, "mixed.png");
        source.Save(mixed, ImageFormat.Png);
        var photo = Path.Combine(folder, "dark.jpg");
        source.Save(photo, ImageFormat.Jpeg);
        foreach (var file in new[] { mixed, photo })
        {
            using var original = new Bitmap(file);
            using var decoded = new PluginImage(ImageOpen.Load(file));
            var output = Path.Combine(folder, Path.GetFileName(file) + "-export.png");
            var settings = new AppSettings();
            var host = new PluginHostServices(settings, (image, _) => Services.SaveImage(image.Image, output, false));
            using var form = host.CreatePreview(decoded);
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-20000, -20000);
            form.Show();
            var view = form.Controls.OfType<ZoomImageViewport>().Single();
            using var displayed = new Bitmap(view.Width, view.Height);
            using (var clear = Graphics.FromImage(displayed)) clear.Clear(Color.White);
            view.DrawToBitmap(displayed, view.ClientRectangle);
            var origin = view.ImageBounds.Location;
            if (file == mixed)
            {
                Check(displayed.GetPixel(origin.X + 20, origin.Y + 20).ToArgb() == Color.White.ToArgb(),
                    "real white highlights remain white");
                Check(displayed.GetPixel(origin.X + 22, origin.Y + 20).R == dark.R, "isolated dark pixel is visible");
            }
            var tools = form.Controls.OfType<ToolStrip>().Single();
            tools.Items["crop"]!.PerformClick();
            var toolbar = form.Controls.OfType<CropToolbar>().Single();
            toolbar.Selection!.DrawFrom(new Point(15, 15), new Point(150, 110), false);
            toolbar.UpdateSelection();
            ((Button)toolbar.Controls["apply-crop"]!).PerformClick();
            tools.Items["copy"]!.PerformClick();
            using var saved = new Bitmap(output);
            Check(saved.Size == new Size(135, 95), "actual crop exported");
            for (var x = 0; x < samples.Length; x++)
            {
                var expected = original.GetPixel(x + 20, 20).ToArgb();
                Check(decoded.Image.GetPixel(x + 20, 20).ToArgb() == expected &&
                    saved.GetPixel(x + 5, 5).ToArgb() == expected, $"source and crop preserve {file} pixel {x}");
            }
            form.Close();
        }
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

    private static void CaptureShortcutHint()
    {
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            var screen = new Rectangle(1920, 270, (int)(1600 * scale), (int)(900 * scale));
            Rectangle Place(Point pointer, Rectangle previous = default) =>
                CaptureForm.ShortcutHintBounds(screen, scale, pointer, previous);
            var left = Place(screen.Location);
            var near = new Point(left.Left + 5, left.Top - (int)(16 * scale));
            var right = Place(near);
            Check(screen.Contains(left) && screen.Contains(right) && right.Bottom == left.Bottom
                && right.Right == screen.Right - (left.Left - screen.Left) && right.Left > left.Right,
                $"initial pointer near hint moves it to the opposite corner at {scale}");
            var edge = new Point(near.X, left.Top - (int)(30 * scale));
            Check(Place(edge, left) == left && Place(edge, right) == right, "small boundary movements do not toggle sides");
            Check(Place(right.Location, right) == left && Place(new Point(screen.Left - 1, left.Top), left) == left,
                "moving away or onto another display restores the hint");
            var narrow = new Rectangle(0, 0, (int)(800 * scale), (int)(600 * scale));
            var point = new Point(narrow.Width / 2, narrow.Bottom - (int)(25 * scale));
            var alternate = CaptureForm.ShortcutHintBounds(narrow, scale, point, default);
            Check(narrow.Contains(alternate) && !alternate.Contains(point) && alternate.Bottom < point.Y,
                "overlapping bottom corners still leave the pointer visible");
        }

        var monitor = Screen.FromPoint(Cursor.Position).Bounds;
        var screenArea = new Rectangle(monitor.Location, new Size(monitor.Width, Math.Min(monitor.Height, 540)));
        var settings = new AppSettings { AutoMagnifier = false, ShowCrosshair = false, DetectWindows = false,
            DetectElements = false, CaptureShortcutHints = true, MaskOpacity = 0 };
        using var capture = new CaptureForm(screenArea, CaptureMode.Snip, settings);
        capture.ClientSize = screenArea.Size;
        _ = capture.Handle;
        var move = typeof(CaptureForm).GetMethod("MovePointer", CaptureMembers)!;
        var paint = typeof(CaptureForm).GetMethod("OnPaint", CaptureMembers)!;
        Rectangle Hint() => (Rectangle)typeof(CaptureForm).GetField("_shortcutHintBounds", CaptureMembers)!.GetValue(capture)!;
        var frozen = (Bitmap)typeof(CaptureForm).GetField("_screenshot", CaptureMembers)!.GetValue(capture)!;
        using (var background = Graphics.FromImage(frozen)) background.Clear(Color.Magenta);
        using var image = new Bitmap(screenArea.Width, screenArea.Height);
        using var graphics = Graphics.FromImage(image);
        void Paint(Rectangle clip)
        {
            graphics.SetClip(clip);
            using var args = new PaintEventArgs(graphics, clip);
            paint.Invoke(capture, [args]);
        }
        var away = new Point(screenArea.Width / 2, screenArea.Height / 2);
        move.Invoke(capture, [away]);
        var home = Hint();
        Paint(capture.ClientRectangle);
        var sample = new Point(home.Left + 12, home.Top + home.Height / 2);
        Check(image.GetPixel(sample.X, sample.Y).ToArgb() != Color.Magenta.ToArgb(), "hint is painted before selection");
        var damage = new List<Rectangle>();
        capture.Invalidated += (_, e) => damage.Add(e.InvalidRect);
        move.Invoke(capture, [sample]);
        var moved = Hint();
        Check(!moved.IsEmpty && !moved.Contains(sample) && damage.Any(r => r.Contains(home))
            && damage.Any(r => r.Contains(moved)) && !damage.Contains(capture.ClientRectangle),
            "moving the hint invalidates both locations without a full overlay repaint");
        foreach (var clip in damage.ToArray()) Paint(clip);
        Check(image.GetPixel(sample.X, sample.Y).ToArgb() == Color.Magenta.ToArgb(), "the original screenshot is restored");
        damage.Clear();
        move.Invoke(capture, [new Point(sample.X + 1, sample.Y)]);
        Check(Hint() == moved && damage.Count == 0, "no repeated hint invalidation while hovering");
        move.Invoke(capture, [away]);
        Check(Hint() == home, "moving away restores the original hint");
        settings.CaptureShortcutHints = false;
        move.Invoke(capture, [sample]);
        Check(Hint().IsEmpty, "disabled shortcut hints remain hidden");
        string MagnifierInfo() => ((CaptureForm.MagnifierFrame)typeof(CaptureForm)
            .GetMethod("MagnifierLayout", CaptureMembers)!.Invoke(capture, [away])!).Info;
        var full = MagnifierInfo();
        Check(full.Contains("Shift"), "hiding the corner bar leaves magnifier shortcuts intact");
        settings.CaptureShortcutHints = true;
        settings.ShowShortcutHints = false;
        capture.RefreshInterfaceHints();
        Check(Hint().IsEmpty && MagnifierInfo() == string.Join('\n', full.Split('\n').Take(2)),
            "master hides both hints but preserves position and color");
        settings.ShowShortcutHints = true;
        settings.MagnifierHints = false;
        capture.RefreshInterfaceHints();
        Check(!Hint().IsEmpty && !MagnifierInfo().Contains("Shift"), "only the magnifier hint stays off");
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
        var displayBounds = new Rectangle(Point.Empty, screen.Size);
        foreach (var (direction, target) in new[] { (1, folder), (1, window), (1, displayBounds),
            (1, displayBounds), (-1, window), (-1, folder), (-1, second) })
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
        Check(navigation.Length == 10 && navigation.All(item => item.TabStop && item.CanFocus),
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
        page = CurrentPage(form);
        Check(position.Y < 0 && page.AutoScrollPosition == position, "returning to a category restores its scroll position");
        Check(page.Controls.OfType<FluentSettingRow>().SelectMany(row => row.Controls.OfType<HotkeyKeycaps>())
            .Any(caps => caps.AccessibleName == "F1"), "the shortcut list uses accessible, shared keycaps");
        FluentButton CaptureEditor() => CurrentPage(form).Controls.OfType<FluentSettingRow>()
            .Single(row => row.Controls.OfType<HotkeyKeycaps>().Any(caps => caps.AccessibleName == "F1"))
            .Controls.OfType<FluentButton>().Single();
        var change = CaptureEditor();
        Check(change.Focus(), "a shortcut editor button can receive keyboard focus");
        form.SelectSubPage(0, 0);
        form.SelectSubPage(PreferencesForm.ControlTab, 0);
        var restored = CaptureEditor();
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
        var source = panel.Controls.OfType<FluentButton>().Where(b => b.DropDown).MinBy(b => b.Left)!;
        CheckDropdownSpacing(source, popup!, list!);
        Check(list!.Items.Cast<string>().Any(option => option.Contains("日本語", StringComparison.Ordinal)),
            "translation language options include their native names");
        var widestOption = list.Items.Cast<string>().Max(option => TextRenderer.MeasureText(option, list.Font,
            new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width);
        var rowInsets = (int)Math.Round(26 * panel.DeviceDpi / 96f) + (int)Math.Round(5 * panel.DeviceDpi / 96f);
        Check(list.GetItemRectangle(list.TopIndex).Width >= widestOption + rowInsets,
            "the shared dropdown fits the longest localized option beside the scrollbar");
        CheckLanguageHover(list, panel);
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

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetUpdateRect(IntPtr window, out Win32.RECT rectangle, bool erase);

    private static void CheckLanguageHover(ListBox list, TranslationPanel panel)
    {
        var selected = list.SelectedIndex;
        var language = panel.SourceLanguage;
        var first = list.GetItemRectangle(list.TopIndex + 1);
        var second = list.GetItemRectangle(list.TopIndex + 2);
        void Hover(Rectangle row, int x) => SendLanguageListMessage(list.Handle, 0x0200, IntPtr.Zero,
            new IntPtr(((row.Top + row.Height / 2) << 16) | x));

        Hover(first, 10);
        list.Update();
        Hover(first, 12);
        Check(!GetUpdateRect(list.Handle, out _, false), "moving inside one language row does not repaint the list");
        Hover(second, 12);
        Check(GetUpdateRect(list.Handle, out var dirty, false) && dirty.Top == first.Top && dirty.Bottom == second.Bottom,
            "hovering another language repaints only the previous and current rows");
        Check(list.SelectedIndex == selected && panel.SourceLanguage == language,
            "hovering a language preserves keyboard selection and does not commit a translation change");
        SendLanguageListMessage(list.Handle, 0x02A3, IntPtr.Zero, IntPtr.Zero); // WM_MOUSELEAVE
    }

    private static void CheckDropdownSpacing(Button owner, ContextMenuStrip popup, ListBox list)
    {
        var anchor = owner.RectangleToScreen(owner.ClientRectangle);
        var gap = (int)Math.Round(FluentChooser.Gap * owner.DeviceDpi / 96f);
        Check(Math.Max(popup.Top - anchor.Bottom, anchor.Top - popup.Bottom) >= gap,
            "the dropdown is separated from its trigger at the current DPI");
        using var row = new Bitmap(list.ClientSize.Width, list.ItemHeight, PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(row);
        var args = new DrawItemEventArgs(graphics, list.Font, new Rectangle(Point.Empty, row.Size),
            list.SelectedIndex, DrawItemState.Selected | DrawItemState.Focus, list.ForeColor, list.BackColor);
        typeof(ListBox).GetMethod("OnDrawItem", CaptureMembers)!.Invoke(list, [args]);
        var surface = AppTheme.Current.Card.ToArgb();
        Check(row.GetPixel(0, row.Height / 2).ToArgb() == surface
            && row.GetPixel(row.Width - 1, row.Height / 2).ToArgb() == surface
            && row.GetPixel(row.Width / 2, 0).ToArgb() == surface
            && row.GetPixel(row.Width / 2, row.Height - 1).ToArgb() == surface,
            "the highlighted row keeps a gutter on all four sides");
        Check(row.GetPixel(row.Width - 12, row.Height / 2).ToArgb() == SnipMenuRenderer.Hover.ToArgb(),
            "the focused row uses the shared menu highlight");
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
        CheckArrowPreviewContrast(arrows);
        SendLanguageListMessage(arrows.Handle, 0x0100, (IntPtr)Keys.End, IntPtr.Zero);
        CloseChooser(arrows, Keys.Enter);
        Check(bar.ArrowStyle == ArrowStyle.TaperedOutline, "the capture toolbar applies the confirmed arrow style");
        Application.DoEvents();

        var shapes = (List<Shape>)typeof(CaptureForm).GetField("_shapes", flags)!.GetValue(capture)!;
        var selected = typeof(CaptureForm).GetField("_selectedAnnotation", flags)!;
        foreach (var id in new[] { "width", "stepsize" })
        {
            if (id == "stepsize") command.Invoke(capture, ["step"]);
            var shape = bar.StartShape(new Point(120, 120), bar.Scale);
            shape.DragTo(new Point(180, 150));
            var original = shape.Width;
            shapes.Add(shape);
            selected.SetValue(capture, shape);
            Application.DoEvents();
            command.Invoke(capture, [id]);
            Application.DoEvents();
            var slider = (AnnotationSizeSlider)Control.FromHandle(GetFocus())!;
            var menu = (ContextMenuStrip)slider.Parent!;
            Check(menu.ClientRectangle.Contains(slider.Bounds), $"{id} popup fits its slider");
            var rows = capture.RectangleToScreen(bar.Bounds);
            var gap = bar.OptionsBounds.Top - bar.MainBounds.Bottom;
            Check(gap > 0 && (menu.Top == rows.Bottom + gap || menu.Bottom == rows.Top - gap),
                $"{id} popup matches the gap between the two toolbar rows");
            void Mouse(string name, int x) => typeof(AnnotationSizeSlider).GetMethod(name, flags)!.Invoke(slider,
                [new MouseEventArgs(MouseButtons.Left, 1, x, slider.Height / 3, 0)]);
            Mouse("OnMouseDown", slider.Width / 3);
            Mouse("OnMouseMove", slider.Width / 2);
            Check(bar.SizePreview.Popup == menu.Bounds, $"{id} previews on the canvas");
            Mouse("OnMouseUp", slider.Width * 2 / 3);
            Check(bar.SizePreview.Popup == null && shape.Width == bar.ActiveWidth * bar.Scale && shape.Width != original,
                $"{id} release clears preview and updates the selected shape at capture DPI");
            menu.Close();
            Application.DoEvents();
            command.Invoke(capture, ["undo"]);
            Check(shapes[^1].Width == original, $"{id} entire drag undoes in one step");
        }

        var work = Screen.FromControl(capture).WorkingArea;
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            var docked = new AnnotationBar { DockedOptions = true, Tool = ToolKind.Rectangle, Scale = scale };
            docked.Layout(Rectangle.Empty, work.Size);
            var origin = capture.PointToClient(new Point(work.Left + 8, work.Bottom - docked.Bounds.Height - 2));
            using var host = new Panel { Location = origin, Size = docked.Bounds.Size };
            capture.Controls.Add(host);
            ContextMenuStrip? widthMenu = null;
            AnnotationOptions.ShowWidthPicker(host, docked, "width", menu => widthMenu = menu, _ => { });
            Application.DoEvents();
            Check(widthMenu is { Visible: true } && widthMenu.Bottom == host.PointToScreen(Point.Empty).Y - docked.RowGap,
                $"bottom edge opens above docked toolbar with matching gap at {scale}");
            widthMenu!.Close();
            Application.DoEvents();
        }
    }

    private static void CheckArrowPreviewContrast(ListBox list)
    {
        var draw = typeof(ListBox).GetMethod("OnDrawItem", CaptureMembers)!;
        int width = list.ClientSize.Width, height = list.ItemHeight;
        int Px(int value) => (int)Math.Round(value * list.DeviceDpi / 96d);
        var folder = Directory.CreateDirectory(Path.Combine(ScrollPluginRoot(), "arrow-previews"));
        Check(list.Items.Count == Enum.GetValues<ArrowStyle>().Length, "all arrow styles have previews");
        foreach (var mode in new[] { "dark", "light", "contrast" })
        {
            using var theme = AppTheme.Override(mode == "dark", highContrast: mode == "contrast");
            using var sample = new Bitmap(width, height * list.Items.Count, PixelFormat.Format24bppRgb);
            using var graphics = Graphics.FromImage(sample);
            for (int i = 0; i < list.Items.Count; i++)
            {
                var bounds = new Rectangle(0, i * height, width, height);
                var args = new DrawItemEventArgs(graphics, list.Font, bounds, i, DrawItemState.None);
                draw.Invoke(list, [args]);
                var surface = sample.GetPixel(width - Px(7), bounds.Top + height / 2);
                int visible = 0;
                for (int x = Px(24); x < width - Px(24); x++)
                    for (int y = bounds.Top; y < bounds.Bottom; y++)
                        if (AppTheme.ContrastRatio(surface, sample.GetPixel(x, y)) >= 3) { visible++; break; }
                Check(visible >= width - Px(80), $"{mode} arrow preview {i} spans the row ({visible} columns)");
                Check(!string.IsNullOrWhiteSpace(list.GetItemText(list.Items[i])), "graphic options keep accessible labels");
                Check(Enumerable.Range(bounds.Top, height).All(y => Math.Abs(y - bounds.Top - height / 2) <= Px(3)
                    || AppTheme.ContrastRatio(sample.GetPixel(width / 2, y), sample.GetPixel(width / 3, y)) < 1.5),
                    "the stroke has no text above or below it");
            }
            sample.Save(Path.Combine(folder.FullName, $"{mode}.png"), ImageFormat.Png);
        }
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
                var label = panel.Controls.OfType<Label>().Single();
                foreach (var status in new[] { "已翻译", "未识别到文字，请调整选区。\r\n请重试。" })
                {
                    panel.SetError(status);
                    using var text = new Bitmap(label.Width, label.Height);
                    label.DrawToBitmap(text, label.ClientRectangle);
                    var lines = Enumerable.Range(0, text.Height).Where(y => Enumerable.Range(0, text.Width)
                        .Any(x => text.GetPixel(x, y).ToArgb() != label.BackColor.ToArgb())).ToArray();
                    Check(lines.Length > 0 && Math.Abs(lines[0] + lines[^1] + 1 - text.Height) <= 4,
                        $"single-line translation status stays centered ({scale}, {width}, {label.Text})");
                }
                panel.SetResult(new TranslationResult("Translated", "en"));
                foreach (var action in panel.Controls.OfType<Button>()
                    .Where(button => button.Tag is "重新翻译" or "复制译文"))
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

    private static void ClipboardTextPins()
    {
        var settings = new AppSettings();
        Bitmap Render(string text, string? html = null) => TextImageRenderer.Render(text, html, settings);
        void SameText(string expected, string html, string message, string fallback = "fallback")
        {
            using var actual = Render(fallback, html);
            using var reference = Render(expected);
            Check(actual.Size == reference.Size, $"{message}: {actual.Size}, expected {reference.Size}");
            AssertPixels(actual, reference, reference.Height);
        }

        var start = string.Concat(Enumerable.Repeat("<div>", 10));
        var end = string.Concat(Enumerable.Repeat("</div>", 10));
        var chat = $"{start}<div>提问</div>{end}\n<div></div>{start}<div>回答</div>{end}";
        var data = new DataObject();
        data.SetText(chat, TextDataFormat.Html);
        using var htmlOnly = TextImageRenderer.FromClipboard(data, settings, out var htmlText);
        Check(htmlText == "提问\r\n回答", "HTML-only pins keep the visible lines without markup");
        using var questions = Render("提问\n回答");
        Check(htmlOnly != null, "a clipboard with only HTML still produces a pin");
        AssertPixels(htmlOnly!, questions, questions.Height);
        data.SetText("纯文本");
        using var formatted = TextImageRenderer.FromClipboard(data, settings, out var formattedText);
        Check(formattedText == htmlText, "unrelated clipboard text cannot override the visible HTML selection");
        AssertPixels(formatted!, questions, questions.Height);
        data.SetText("提问\n\t回答  ");
        using var matched = TextImageRenderer.FromClipboard(data, settings, out var matchedText);
        Check(matchedText == "提问\n\t回答  ", "matching HTML and Unicode keep source whitespace");
        data.SetText("纯文本");
        settings.IgnoreHtml = true;
        using var plain = TextImageRenderer.FromClipboard(data, settings, out var plainText);
        Check(plainText == "纯文本", "ignoring HTML also ignores it for copy all");
        using var plainExpected = Render("纯文本");
        AssertPixels(plain!, plainExpected, plainExpected.Height);
        var legacy = JsonSerializer.Deserialize<AppSettings>("""{"IgnoreFilePaths":true}""")!;
        foreach (var address in new[] { @"C:\sample.txt", "\"" + AppContext.BaseDirectory + "\"",
            "\"D:\\中文 目录\\home\"\r\n\"D:\\work\\第二张.png\"", @"\\server\share\a b", "file:///D:/folder/file.txt" })
        {
            var copied = new DataObject();
            copied.SetText(address, TextDataFormat.UnicodeText);
            using var actual = TextImageRenderer.FromClipboard(copied, legacy, out var original);
            Check(original == address, "source paths keep quotes, spaces and line endings");
            using var reference = TextImageRenderer.Render(address, null, legacy);
            Check(actual != null && actual.Size == reference.Size, "copied address produces a text pin even with legacy settings");
            AssertPixels(actual!, reference, reference.Height);
        }
        data.SetText("纯文本");
        settings.IgnoreHtml = false;
        settings.TextToImage = false;
        Check(TextImageRenderer.FromClipboard(data, settings, out var disabled) == null && disabled == null,
            "respect the text conversion switch");
        settings.TextToImage = true;
        SameText("提问\n回答", $"Version:1.0\r\n<html>前<!--StartFragment-->{chat}<!--EndFragment-->后</html>",
            "nested chat wrappers add neither blank rows nor a trailing margin");
        SameText("甲\n\n乙", "甲<br><br>乙<br>", "explicit blank line inside a selection");
        SameText("甲\n\n乙", "甲<br><br><br><br><br>乙", "excessive HTML breaks leave one blank line");
        SameText("甲\n\n\n乙", "<pre>甲\n\n\n乙</pre>", "verbatim code retains repeated blank lines");
        SameText("甲\n\n\n乙", "<pre>甲<br><br><br>乙</pre>", "explicit breaks inside code retain blank lines");
        SameText("行首\n行尾", "<div>行首</div><div>\u200b</div><div>行尾</div>", "empty editor placeholder does not create a row");
        SameText("hello world", "<div> hello <span> world </span></div>", "inline HTML whitespace");
        SameText("源文本", "<style>p{}</style><div><br></div>", "empty HTML falls back to Unicode text", "源文本");
        SameText("代码\n    return a < b;", "<pre>代码\n    return a &lt; b;</pre>", "code preserves indentation");
        SameText("甲    乙\n丙    丁", "<table><tr><td>甲</td><td>乙</td></tr><tr><td>丙</td><td>丁</td></tr></table>",
            "table cells and rows stay separate");
        SameText("甲\n乙", "甲<div>乙</div>", "a block following inline text starts a new line");
        SameText("甲\n乙", "甲<div hidden>复制按钮</div><span style='display: none'>菜单</span><div>乙</div>",
            "hidden controls do not leak into pasted content");
        SameText("甲\n乙", "甲<div>&nbsp;</div><div>　</div><div>乙</div>", "empty web layout spacers");
        SameText("甲\n乙", "甲<div><br></div><div><br></div>乙", "empty layout blocks containing placeholder breaks");
        SameText("甲\n乙", "<div>甲</div>\n<div style='white-space: pre-wrap'>乙</div>", "HTML source indentation");
        SameText("开头\n    结尾", "<span style='white-space:pre-wrap'>开头\n    结尾</span>", "pre-wrapped text");
        SameText("甲\n乙", "<!--startfragment--><div>甲</div><!-- added > note -->乙<!--endfragment-->", "fragment comments");
        const string header = "Version:1.0\r\nStartFragment:{0:D10}\r\nEndFragment:{1:D10}\r\n";
        const string prefix = "<html>未选中";
        var offset = System.Text.Encoding.UTF8.GetByteCount(string.Format(header, 0, 0) + prefix);
        var selection = string.Format(header, offset, offset + 6) + prefix + "中文未选中</html>";
        SameText("中文", selection, "CF_HTML byte offsets exclude surrounding UTF-8 content");
        SameText("原文", string.Format(header, 10, 999999) + "<div>错误的范围</div>", "invalid fragment range", "原文");
        SameText("a b", "<span>a</span> <span>b</span>", "space between inline runs");
        SameText("段落", "<div title='is hidden here'>段落</div>", "hidden in an attribute value does not suppress text");
        SameText("正文", "<div style='overflow: hidden'>正文</div>", "clipped containers still contain text");
        SameText("甲\n乙", "甲<script>if (a < b) alert('x');</script><div>乙</div>", "ignore scripts with comparisons");
        SameText("甲\n乙", "甲<div hidden><div>子项</div>隐藏的结尾</div><div>乙</div>", "nested hidden text");
        using var aligned = Render("", "<div>一二三四五六</div><div style='text-align:right'>右</div><div align='center'>中</div><div>左</div>");
        var inset = settings.TextImageMargin;
        int FirstInk(int row)
        {
            var height = (aligned.Height - inset * 2) / 4;
            for (var x = 0; x < aligned.Width; x++)
            for (var y = inset + height * row; y < inset + height * (row + 1); y++)
                if (aligned.GetPixel(x, y).ToArgb() != settings.TextImageBackground) return x;
            throw new InvalidOperationException($"Missing text in aligned row {row}.");
        }
        Check(FirstInk(1) > FirstInk(2) && FirstInk(2) > FirstInk(3), "alignment follows the fragment and ends with its container");
        using var rich = Render("", "<b>粗体</b>正文");
        using var styled = Render("", "<span style='font-weight: 700'>粗体</span>正文");
        AssertPixels(styled, rich, rich.Height);
        using var single = Render("甲");
        using var paragraph = Render("", "<p>甲</p><p>乙</p>");
        var lineHeight = single.Height - settings.TextImageMargin * 2;
        var gap = paragraph.Height - single.Height - lineHeight;
        Check(gap > 0 && gap < lineHeight, "paragraphs have a compact gap");
        using var list = Render("", "<ul><li><p>甲</p></li><li>乙</li></ul>");
        Check(list.Width > single.Width && list.Height == single.Height + lineHeight, "bullets and compact list items");
        using var ordered = Render("", "<ol start='12'><li>甲</li></ol>");
        Check(ordered.Width > list.Width, "ordered lists retain their starting number");
        settings.IgnoreHtml = true;
        SameText("A\n\n  B", "<p>ignored</p>", "plain text line endings and indentation", "A\r\n\r\n  B");
        settings.IgnoreHtml = false;
        using var six = Render("一二三四五六");
        settings.TextImageMaxWidth = six.Width + 1;
        using var punctuated = Render("一二三四五六。");
        using var expected = Render("一二三四五\n六。");
        AssertPixels(punctuated, expected, expected.Height);
        settings.TextImageMaxWidth = 12000;
        using var twenty = Render(new string('文', 20));
        settings.TextImageMaxWidth = twenty.Width + 1;
        using var shortTail = Render(new string('文', 20) + "败。");
        using var balanced = Render(new string('文', 18) + "\n文文败。");
        AssertPixels(shortTail, balanced, balanced.Height);
        using var phrase = Render("hello world");
        settings.TextImageMaxWidth = phrase.Width - 2;
        using var words = Render("hello world");
        using var split = Render("hello\nworld");
        AssertPixels(words, split, split.Height);
        settings.TextImageMaxWidth = 900;
        using var wide = Render("一二三四五六七八九十");
        settings.TextImageMaxWidth = wide.Width + 1;
        using var version = Render("一二三四五六七八0.5.15");
        using var versionLines = Render("一二三四五六七八\n0.5.15");
        AssertPixels(version, versionLines, versionLines.Height);
        settings.TextImageMaxWidth = 100;
        settings.TextImageMargin = 80;
        using var narrow = Render("superlongword12345");
        Check(narrow.Width <= 100 && narrow.Height > 100, "long words wrap within narrow pins");
        try
        {
            using var excessive = Render(new string('\n', 5000));
            Check(false, "blank rows also count towards the image height limit");
        }
        catch (InvalidOperationException ex) when (ex.Message == UiText.T("文字过长，请分段转换为贴图。")) { _checks++; }
    }

    private static void PinDesktopChecks()
    {
        CheckTextPinDrag();
        PinFlashChecks();
        LongPinChecks();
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

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetKeyboardState([System.Runtime.InteropServices.Out] byte[] keys);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetKeyboardState(byte[] keys);

    // MouseEventArgs omits modifiers. Scope them to this thread's synthetic event.
    private static void WithModifiers(Keys modifiers, Action action)
    {
        var previous = new byte[256];
        if (!GetKeyboardState(previous)) throw new System.ComponentModel.Win32Exception();
        var keys = (byte[])previous.Clone();
        void Set(Keys flag, Keys key, Keys left, Keys right)
        {
            keys[(int)key] = keys[(int)left] = modifiers.HasFlag(flag) ? (byte)0x80 : (byte)0;
            keys[(int)right] = 0;
        }
        Set(Keys.Shift, Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey);
        Set(Keys.Control, Keys.ControlKey, Keys.LControlKey, Keys.RControlKey);
        Set(Keys.Alt, Keys.Menu, Keys.LMenu, Keys.RMenu);
        keys[(int)Keys.Space] = 0;
        if (!SetKeyboardState(keys)) throw new System.ComponentModel.Win32Exception();
        try { action(); }
        finally
        {
            if (!SetKeyboardState(previous)) throw new System.ComponentModel.Win32Exception();
        }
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
        void Mouse(string name, Point position, bool shift = false)
        {
            WithModifiers(shift ? Keys.Shift : Keys.None,
                () => Call(name, new MouseEventArgs(MouseButtons.Left, 1, position.X, position.Y, 0)));
        }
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
            $"right handle should only widen text by 44px: {initial} -> {wideBounds}, handle={right}, " +
            $"DPI={capture.DeviceDpi}");

        var bottom = Handle(wideBounds, rightEdge: false);
        var taller = new Point(bottom.X, bottom.Y + 28);
        Mouse("OnMouseDown", bottom);
        Mouse("OnMouseMove", taller);
        Mouse("OnMouseUp", taller);
        var tallBounds = text.Bounds(graphics);
        Check(Math.Abs(tallBounds.Height - wideBounds.Height - 28) < 1 && Math.Abs(tallBounds.Width - wideBounds.Width) < 1,
            $"bottom handle should only stretch text by 28px: {wideBounds} -> {tallBounds}, handle={bottom}, " +
            $"DPI={capture.DeviceDpi}");

        right = Handle(tallBounds, rightEdge: true);
        Mouse("OnMouseDown", right);
        Mouse("OnMouseMove", new Point(right.X - 20, right.Y), shift: true);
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
        using var padded = new Bitmap(48, 48);
        using (var g = Graphics.FromImage(padded)) g.FillRectangle(Brushes.MediumPurple, 4, 13, 24, 24);
        using var resource = typeof(AppSettings).Assembly.GetManifestResourceStream("SnipLite.Bundled.ScrollCapture.icon.png")!;
        using var scroll = new Bitmap(resource);
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        foreach (var dark in new[] { false, true })
        {
            using var theme = AppTheme.Override(dark);
            var bar = new AnnotationBar
            {
                Scale = scale, CanUndo = true, CanRedo = true,
                PluginButtons = [(scrollId, "Scroll", scroll), ("test/padded", "Padded", padded)]
            };
            bar.Layout(new Rectangle(100, 20, 300, 40), new Size(1800, 700));
            using var image = new Bitmap(bar.MainBounds.Right + 2, bar.MainBounds.Bottom + 2);
            using (var g = Graphics.FromImage(image)) bar.Render(g);
            foreach (var (button, id) in bar.Items)
            {
                var ink = VisibleIcon(image, button, AppTheme.Current.Card);
                Check(Math.Abs(ink.Left + ink.Right - button.Left - button.Right) <= 2 &&
                    Math.Abs(ink.Top + ink.Bottom - button.Top - button.Bottom) <= 2, $"{id} visible artwork is centered at {scale}");
                Check(Math.Abs(ink.Height - 16 * scale) <= 1 && ink.Width <= 22 * scale + 1,
                    $"{id} visible artwork measures {ink.Size} at {scale} (dark={dark})");
            }
        }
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

        foreach (var size in new[] { 16, 20, 24, 32 })
        foreach (var glyph in new[] { "pause", "resume", "undo", "finish", "close" })
        {
            using var bitmap = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.White);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                ScrollDrawing.Glyph(g, glyph, new Rectangle(Point.Empty, bitmap.Size), Color.Black);
            }
            var ink = VisibleIcon(bitmap, new Rectangle(Point.Empty, bitmap.Size), Color.White);
            Check(Math.Abs(ink.Height - .75 * size) <= 1 && Math.Abs(ink.Top + ink.Bottom - size) <= 2
                && Math.Abs(ink.Left + ink.Right - size) <= 2, $"scroll {glyph} fits centered at {size}px ({ink})");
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

    private static Rectangle VisibleIcon(Bitmap image, Rectangle button, Color background)
    {
        var left = button.Right;
        var top = button.Bottom;
        var right = button.Left;
        var bottom = button.Top;
        for (var y = button.Top; y < button.Bottom; y++)
        for (var x = button.Left; x < button.Right; x++)
        {
            var pixel = image.GetPixel(x, y);
            if (Math.Abs(pixel.R - background.R) + Math.Abs(pixel.G - background.G)
                + Math.Abs(pixel.B - background.B) < 95) continue;
            left = Math.Min(left, x);
            top = Math.Min(top, y);
            right = Math.Max(right, x + 1);
            bottom = Math.Max(bottom, y + 1);
        }
        return Rectangle.FromLTRB(left, top, right, bottom);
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
        Check(FrameMatcher.Match(b, a) == new FrameMatch(MatchKind.Reverse, 37), "known reverse offset");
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
                var reverse = FrameMatcher.Match(new(next), new(baseline));
                Check(reverse == new FrameMatch(MatchKind.Reverse, offset), $"upward text viewport height={height}, offset={offset}, actual={reverse}");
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
            Check(FrameMatcher.Match(b, a) == new FrameMatch(MatchKind.Reverse, offset), "fixed edge matching retains reverse distance");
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
            Field(session, "_unchangedAttempts", 2);
            for (var attempt = 0; attempt < 5 && !Value<bool>(session, "_paused"); attempt++)
            {
                Field(session, "_scrollIssuedAt", Environment.TickCount64 - 1000);
                Tick(session);
            }
            Check(Value<bool>(session, "_paused") && !Value<bool>(session, "_finishing") && finish.Enabled &&
                Value<AutoScrollController?>(session, "_scroller") is null && Value<PluginImage?>(session, "_result") is null,
                "a stitched page reaching the bottom pauses for explicit finish and releases scrolling");
            Descendants(session).OfType<ScrollToggle>().Single().Checked = false;
            host.Offset = 0;
            Tick(session);
            Check(!Value<bool>(session, "_paused") && Value<ScrollImageStore>(session, "_store").LiveTop == 0,
                "turning auto off after reaching the bottom immediately accepts a manual reverse");
        }
        foreach (var stop in new[] { "running", "alignment", "in-flight" })
        {
            var handoffRegion = new Rectangle(0, 0, 160, 120);
            using var host = new RecoveryHost(source) { Offset = 80 };
            using var session = new ScrollUiPreview(host, handoffRegion, host.Target) { Location = new Point(-20000, -20000) };
            session.Show();
            using var first = host.CaptureRegion(handoffRegion);
            var store = new ScrollImageStore(first);
            Field(session, "_store", store);
            using var auto = new AutoScrollController(host.Target);
            auto.Start();
            Field(session, "_scroller", auto);
            host.Target.OnStep = () => { host.Offset += 55; return true; };
            for (int i = 0; i < 8; i++) Tick(session);
            Check(store.LiveTop == 110 && store.Height == 230, "two automatic steps stitched");
            if (stop == "alignment")
            {
                host.Target.OnStep = () => { host.Offset = 360; return true; };
                for (int i = 0; i < 7; i++) Tick(session);
                Check(Value<bool>(session, "_paused"), "failed alignment pauses the automatic controller");
            }
            if (stop == "in-flight") { Tick(session); Tick(session); }
            int steps = host.Target.Steps;
            Descendants(session).OfType<ScrollToggle>().Single().Checked = false;
            if (stop == "in-flight")
            {
                Tick(session);
                Check(store.Tail == 165, "manual sampling accepts the pending wheel movement once");
            }
            foreach (int offset in new[] { 45, 75, 130, 185, 245, 280 })
            {
                host.Offset = offset;
                Tick(session);
                Check(store.LiveTop == offset - 45, $"manual recovery after {stop}: {offset}, top={store.LiveTop}");
            }
            Check(host.Target.Steps == steps && store.Height == 355, "manual growth at both ends sends no further wheel inputs");
            host.Offset = 130;
            Tick(session);
            var above = Descendants(session).OfType<Button>().Single(b => b.Name == "trim-above");
            var below = Descendants(session).OfType<Button>().Single(b => b.Name == "trim-below");
            Check(above.Enabled && below.Enabled && store.LiveTop == 85, "both cuts available inside a stitched page");
            above.PerformClick();
            Check(store.KeepTop == 85 && store.FollowsLatest && !above.Enabled, "trim above only changes the start");
            below.PerformClick();
            Check(store.KeepBottom == 205 && !below.Enabled, "trim below preserves the last selected row");
            using var result = store.Build();
            using var expected = host.CaptureRegion(handoffRegion);
            AssertPixels(result, expected, handoffRegion.Height);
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
                var trimButtons = Descendants(form).OfType<FluentButton>().Where(b => b.Name.StartsWith("trim-")).ToArray();
                Check(trimButtons.Length == 2 && trimButtons.All(b => b.Width == b.Height && !b.Enabled &&
                    FluentIcons.HasIcon(b.ImageKey) && !string.IsNullOrEmpty(b.AccessibleName)), "host trim icons and accessible labels");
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
        if (automatic)
        {
            Descendants(session).OfType<ScrollToggle>().Single().Checked = false;
            host.Offset = 0;
            tick(session);
            Check(store.LiveTop == 0 && store.FixedEdges == edges, "handoff keeps fixed margins while reversing");
            host.Offset = 2 * offset;
            tick(session);
            Check(store.LiveTop == store.Tail && store.Count == 3 && host.Target.Steps == 2,
                "manual traversal after auto does not duplicate fixed content or issue wheel input");
        }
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


    private static void ImageActions()
    {
        var work = new Rectangle(-1920, -80, 1920, 1040);
        var normal = PluginImagePreview.PreviewBounds(work, new Size(916, 759));
        Check(normal == new Rectangle(-1418, 60, 916, 759), "preview centers on a negative-coordinate monitor");
        var highDpi = PluginImagePreview.PreviewBounds(work, new Size(1374, 1139));
        Check(work.Contains(highDpi) && highDpi.Width == 1374 && highDpi.Height == 1040,
            "the entire 150% preview including caption fits above the taskbar");
        var portrait = new Rectangle(1920, 32, 900, 1440);
        Check(PluginImagePreview.PreviewBounds(portrait, new Size(1832, 1518)) == portrait,
            "a portrait display at 200% constrains both dimensions");
        Check(PluginImagePreview.PreviewBounds(work, new Size(850, 560), new Point(-350, 600)) ==
            new Rectangle(-850, 400, 850, 560), "cross-monitor resize moves the preview inside the work area");
        var userPlacement = new Rectangle(-1700, 120, 900, 600);
        Check(PluginImagePreview.PreviewBounds(work, userPlacement.Size, userPlacement.Location) == userPlacement,
            "a valid user placement survives a DPI change");
        var settings = new AppSettings { PinZoomModifiers = Keys.None, PinOpacityModifiers = Keys.None,
            PinZoomAtCursor = false, HistoryImageLimit = 0, RememberImageExtension = true, LastImageExtension = ".jpeg" };
        using var pin = new PinForm(new Bitmap(200, 100), null, 100, settings);
        var pinType = typeof(PinForm);
        float Scale() => (float)pinType.GetField("_scale", CaptureMembers)!.GetValue(pin)!;
        void PinKey(Keys key) => pinType.GetMethod("OnKeyDown", CaptureMembers)!.Invoke(pin, [new KeyEventArgs(key)]);
        PinKey(Keys.OemMinus);
        Check(Scale() < 1 && pin.Opacity == 1, "zoom wins a conflicting keyboard binding");
        PinKey(Keys.Add);
        Check(Math.Abs(Scale() - 1) < .001, "keypad and regular keys share the zoom rule");
        settings.PinOpacityModifiers = Keys.Control;
        PinKey(Keys.Control | Keys.Subtract);
        Check(pin.Opacity < 1 && Math.Abs(Scale() - 1) < .001, "a distinct opacity binding still works");
        using var secondPin = new PinForm(new Bitmap(60, 60), null, 100, settings);
        var trayHint = UiText.T("已开启鼠标穿透，可在托盘菜单恢复鼠标操作。");
        Check(pin.MouseThroughHint() == trayHint, "unbound click-through only suggests tray recovery");
        settings.MouseThroughHotkey = Keys.Control | Keys.Shift | Keys.F8;
        Check(pin.MouseThroughHint() == trayHint, "an unavailable shortcut is not advertised");
        settings.RegisteredMouseThroughHotkey = settings.MouseThroughHotkey;
        Check(pin.MouseThroughHint().Contains(HotkeyDefinitions.Format(settings.MouseThroughHotkey)) &&
            pin.MouseThroughHint().Contains(trayHint), "registered shortcut and tray recovery are both shown");
        settings.PinMenuShortcuts = false;
        Check(pin.MouseThroughHint() == trayHint && settings.HotkeysEnabled, "hidden key keeps mouse recovery instructions");
        settings.PinMenuShortcuts = true;
        settings.HotkeysEnabled = false;
        Check(pin.MouseThroughHint() == trayHint, "disabled shortcuts are omitted");
        settings.HotkeysEnabled = true;
        settings.MouseThroughHotkey = Keys.Alt | Keys.F9;
        Check(pin.MouseThroughHint() == trayHint, "rebinding does not advertise a stale shortcut");
        settings.RegisteredMouseThroughHotkey = settings.MouseThroughHotkey;
        Check(secondPin.MouseThroughHint().Contains(HotkeyDefinitions.Format(settings.MouseThroughHotkey)),
            "existing pins use the newly registered shortcut");
        Check(!System.Text.Json.JsonSerializer.Serialize(settings).Contains(nameof(settings.RegisteredMouseThroughHotkey)),
            "registration state is never persisted");
        var notifications = Toast.Preferences;
        try
        {
            Toast.Configure(new AppSettings { ShowToast = false });
            foreach (var target in new[] { pin, secondPin })
                pinType.GetMethod("ToggleMouseThrough", CaptureMembers)!.Invoke(target, null);
            Check(PinForm.HasMouseThrough, "the tray offers recovery for click-through pins");
            PinForm.RestoreMouseInput();
            Check(!PinForm.HasMouseThrough, "one tray action restores mouse input on all pins");
        }
        finally { Toast.Configure(notifications); }

        using var input = new PluginImage(new Bitmap(200, 100));
        input.Image.SetPixel(0, 10, Color.Red);
        using var preview = new PluginImagePreview(input, settings, (_, _) => { }, new FakeHost());
        var type = typeof(PluginImagePreview);
        T Field<T>(string name) => (T)type.GetField(name, CaptureMembers)!.GetValue(preview)!;
        var panelCrop = Field<CropToolbar>("_cropPanel");
        Bitmap Current() => (Bitmap)type.GetProperty("Current", CaptureMembers)!.GetValue(preview)!;
        void Crop(int first, int last)
        {
            Field<ToolStrip>("_tools").Items["crop"]!.PerformClick();
            var crop = panelCrop.Selection!;
            crop.DrawFrom(new Point(crop.Image.Left, crop.Image.Top + first),
                new Point(crop.Image.Right, crop.Image.Bottom - last), false);
            panelCrop.UpdateSelection();
            type.GetMethod("Crop", CaptureMembers)!.Invoke(preview, null);
        }
        void Key(Keys key) => type.GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(preview, [new Message(), key]);
        var single = new CropSelection(new Rectangle(0, 0, 200, 100));
        single.Resize(single.Bounds, 1, 0, 120, false);
        Check(single.Bounds == new Rectangle(0, 99, 200, 1), "edge drag retains at least one source row");
        Crop(10, 15);
        Crop(5, 20);
        Check(Current().Height == 50, "successive crops use the retained rows");
        Key(Keys.Control | Keys.Z);
        Check(Current().Height == 75 && Current().GetPixel(0, 0).ToArgb() == Color.Red.ToArgb(), "undo restores the previous rows");
        Key(Keys.Control | Keys.Z);
        Check(ReferenceEquals(Current(), input.Image), "undo returns to the borrowed original");
        Crop(8, 4);
        Field<ToolStrip>("_tools").Items["image-reset"]!.PerformClick();
        Check(ReferenceEquals(Current(), input.Image), "reset restores all rows");
        Key(Keys.Control | Keys.Z);
        Check(Current().Height == 88, "reset can be undone");
        settings.LastImageExtension = ".JPEG";
        using var dialog = Services.CreateImageSaveDialog(settings);
        Check(dialog.FilterIndex == 2 && dialog.Filter.Contains("*.jpeg", StringComparison.OrdinalIgnoreCase),
            "both JPEG extensions select the same save filter");
        using (var panel = new Panel())
        using (var name = new TextBox { Parent = panel })
        using (var types = new ComboBox { Parent = panel, DropDownStyle = ComboBoxStyle.DropDownList })
        {
            var filters = dialog.Filter.Split('|');
            types.Items.AddRange([filters[0], filters[2]]);
            types.SelectedIndex = 1;
            _ = types.Handle;
            var sync = new ImageSaveFilter(dialog);
            void TypeName(string fileName, int index)
            {
                name.Text = fileName;
                sync.Update(panel.Handle, name.Handle);
                Check(types.SelectedIndex == index && name.Text == fileName, $"live format selection for {fileName}");
            }
            TypeName("image.PnG", 0);
            TypeName("image.j", 0);
            TypeName("image.JPEG", 1);
            TypeName("image.png", 0);
            TypeName("image.jpg", 1);
            types.SelectedIndex = 0;
            TypeName("image.jpg", 0);
            TypeName("image", 0);
            types.Items[1] = "Other";
            TypeName("image.jpeg", 0);
        }
        void ConfirmFileName(string fileName, int expected)
        {
            dialog.FileName = fileName;
            typeof(FileDialog).GetMethod("OnFileOk", CaptureMembers)!.Invoke(dialog, [new System.ComponentModel.CancelEventArgs()]);
            Check(dialog.FilterIndex == expected, $"the save dialog synchronizes its filter with {fileName}");
        }
        ConfirmFileName("image.PNG", 1);
        ConfirmFileName("image.JpEg", 2);
        ConfirmFileName("image", 2);
        ConfirmFileName("image.png", 1);
        ConfirmFileName("image.jpg", 2);
        Check(settings.LastImageExtension == ".JPEG", "choosing a filter alone does not persist the format");
        settings.RememberImageExtension = false;
        var folder = Directory.CreateTempSubdirectory("SnipLite-format-");
        try
        {
            foreach (var extension in new[] { ".jpg", ".JPEG", ".png" })
            {
                var path = Path.Combine(folder.FullName, "crop" + extension);
                var png = extension == ".png";
                Services.SaveSelectedImage(Current(), path, png ? 2 : 1, settings);
                using var saved = new Bitmap(path);
                Check(saved.Height == 88 && saved.RawFormat.Guid == (png ? ImageFormat.Png : ImageFormat.Jpeg).Guid,
                    $"explicit {extension} overrides the mismatched filter and saves the cropped image");
            }
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void SettingsRecovery()
    {
        var folder = Directory.CreateTempSubdirectory("SnipLite-settings-");
        try
        {
            var path = Path.Combine(folder.FullName, "settings.json");
            var backup = path + ".bak";
            var settings = new AppSettings { CaptureHotkey = Keys.F8, SaveDirectory = folder.FullName };
            settings.SaveTo(path);
            settings.CaptureHotkey = Keys.F9;
            settings.SaveTo(path);
            Check(AppSettings.LoadFrom(path).CaptureHotkey == Keys.F9, "the valid primary file takes precedence");
            var goodBackup = File.ReadAllText(backup);
            File.WriteAllText(path, "{broken");
            var recovered = AppSettings.LoadFrom(path);
            Check(recovered.CaptureHotkey == Keys.F8 && recovered.SaveDirectory == folder.FullName,
                "restore the hotkey and output folder from the last valid backup");
            recovered.ShowCrosshair = false;
            recovered.SaveTo(path);
            Check(File.ReadAllText(backup) == goodBackup, "saving after recovery preserves the good backup");
            Check(folder.GetFiles("*.corrupt*").Any(file => File.ReadAllText(file.FullName) == "{broken"),
                "the damaged primary is preserved for inspection");
            Check(AppSettings.LoadFrom(path) is { CaptureHotkey: Keys.F8, ShowCrosshair: false },
                "the repaired primary includes later edits");
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Check(AppSettings.LoadFrom(path).CaptureHotkey == Keys.F8, "a locked primary permits backup recovery");
                try { settings.SaveTo(path); throw new InvalidOperationException("locked file was overwritten"); }
                catch (IOException) { }
            }
            Check(File.ReadAllText(backup) == goodBackup && !AppSettings.LoadFrom(path).ShowCrosshair,
                "a failed write leaves both files intact");
            File.WriteAllText(path, "null");
            File.WriteAllText(backup, "invalid");
            Check(AppSettings.LoadFrom(path).CaptureHotkey == Keys.F1, "use defaults when both files are damaged");
            Check(!folder.GetFiles("*.tmp").Any(), "no temporary settings files left after failure");
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void ScrollFinishRecovery()
    {
        static void PumpUntil(Func<bool> ready)
        {
            var deadline = Environment.TickCount64 + 5000;
            while (!ready() && Environment.TickCount64 < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(1);
            }
            Check(ready(), "scroll session completed the pending operation");
        }

        var region = new Rectangle(0, 0, 160, 120);
        using var source = new Bitmap(160, 240);
        var random = new Random(71);
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
            source.SetPixel(x, y, Color.FromArgb(random.Next(256), random.Next(256), random.Next(256)));
        foreach (var automatic in new[] { false, true })
        {
            using var host = new RecoveryHost(source);
            using var session = new ScrollCaptureForm(host, region, CancellationToken.None, host.Target, automatic);
            _ = session.Handle;
            var completion = ScrollCapturePlugin.ObserveCompletion(session);
            var type = typeof(ScrollCaptureForm);
            using var first = host.CaptureRegion(region);
            var store = new ScrollImageStore(first);
            store.Trim(fromTop: true, 5);
            type.GetField("_store", CaptureMembers)!.SetValue(session, store);
            var timer = (System.Windows.Forms.Timer)type.GetField("_timer", CaptureMembers)!.GetValue(session)!;
            timer.Start();
            void Finish()
            {
                var task = (Task)type.GetMethod("FinishAsync", CaptureMembers)!.Invoke(session, null)!;
                PumpUntil(() => task.IsCompleted);
                task.GetAwaiter().GetResult();
            }
            using (File.Open(store.Strips[0].Path, FileMode.Open, FileAccess.Read, FileShare.None))
                Finish();
            Check(!completion.IsCompleted && store.KeepTop == 5 && store.Height == 120,
                "failed composition preserves the session and retained rows");
            var resume = Descendants(session).OfType<SnipLite.ScrollCapture.ScrollButton>().Single(button => button.Glyph == "resume");
            host.Offset = 40;
            var before = host.Captures;
            typeof(Control).GetMethod("OnClick", CaptureMembers)!.Invoke(resume, [EventArgs.Empty]);
            Check(timer.Enabled && resume.Glyph == "pause", "resume after a failed finish restarts sampling");
            PumpUntil(() => store.Tail == 40);
            Check(host.Captures > before, "timer acquired a new frame after resume");
            Finish();
            PumpUntil(() => completion.IsCompleted);
            using var result = completion.GetAwaiter().GetResult();
            using var expected = source.Clone(new Rectangle(0, 5, 160, 155), PixelFormat.Format32bppArgb);
            AssertPixels(result!.Image, expected, 155);
        }
    }

    private static void LongReviewDrag()
    {
        var region = new Rectangle(0, 0, 1440, 900);
        using var frame = new Bitmap(region.Width, region.Height);
        using var host = new RecoveryHost(frame);
        using var preview = new ScrollProgressPreview(host) { ClientSize = new Size(194, 900) };
        using var outline = new CaptureOutline(region, Color.Blue);
        using var rendered = new Bitmap(outline.Width, outline.Height);
        void PaintStrip(int index)
        {
            using var graphics = Graphics.FromImage(frame);
            graphics.Clear(Color.FromArgb(index * 10, 127, 213));
            for (var row = 0; row < frame.Height; row += 30)
                graphics.DrawString($"Long preview {index} row {row}", SystemFonts.DefaultFont, Brushes.Black, 20, row);
        }
        PaintStrip(0);
        using var store = new ScrollImageStore(frame);
        for (var index = 1; index <= 20; index++)
        {
            PaintStrip(index);
            Check(store.Append(frame, new FrameSample(frame), 450), "append a full-width preview strip");
        }
        preview.UpdateImage(store, null);
        outline.CacheRows(store.ReadRows(0, 1800), 0);
        foreach (var cached in new[] { true, false })
        {
            var times = new List<double>();
            for (var i = 0; i < 60; i++)
            {
                var top = cached ? (i * 17) % 900 : store.Tail - i * 113;
                var begin = System.Diagnostics.Stopwatch.GetTimestamp();
                store.MoveView(top);
                var available = outline.ShowView(preview, store);
                outline.DrawToBitmap(rendered, outline.ClientRectangle);
                times.Add(System.Diagnostics.Stopwatch.GetElapsedTime(begin).TotalMilliseconds);
                var expected = top / 450;
                Check(available == cached && rendered.GetPixel(703, 453).R == expected * 10,
                    $"long image tracks the expected strip (row {top}, actual {rendered.GetPixel(703, 453).R}, expected {expected * 10})");
            }
            times.Sort();
            Console.WriteLine($"1440x9900, cached={cached}, median {times[30]:F2} ms, p95 {times[56]:F2} ms");
        }
    }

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
        type.GetField("_progress", CaptureMembers)!.SetValue(session, preview);
        _ = preview.Handle;
        preview.ClientSize = new Size(194, 410);
        preview.UpdateImage(store, null);
        var bounds = preview.ImageBounds;
        var clickX = bounds.Left + bounds.Width / 2;
        var clickY = bounds.Top + bounds.Height / 2;
        void Mouse(string method, int row) => typeof(ScrollProgressPreview).GetMethod(method, CaptureMembers)!
            .Invoke(preview, [new MouseEventArgs(MouseButtons.Left, 1, clickX, row, 0)]);
        void Leave() => typeof(ScrollProgressPreview).GetMethod("OnMouseLeave", CaptureMembers)!.Invoke(preview, [EventArgs.Empty]);
        void WaitForReview(bool visible = true)
        {
            var deadline = Environment.TickCount64 + 5000;
            while ((bool)type.GetField("_busy", CaptureMembers)!.GetValue(session)! && Environment.TickCount64 < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(1);
            }
            Check((outline.Region is null) == visible && !(bool)type.GetField("_busy", CaptureMembers)!.GetValue(session)!,
                "review paints independently of the capture sampling timer");
        }
        Mouse("OnMouseDown", clickY);
        Check(outline.Region is null, "a click exposes the preview immediately, before decoding finishes");
        Mouse("OnMouseUp", clickY);
        var captures = host.Captures;
        WaitForReview();
        using var rendered = new Bitmap(outline.Width, outline.Height);
        outline.DrawToBitmap(rendered, outline.ClientRectangle);
        Check(host.Captures == captures && rendered.GetPixel(33, 93) == source.GetPixel(30, 150),
            "review renders the requested rows in the capture frame without sampling the desktop");
        using (File.Open(store.Strips[0].Path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Mouse("OnMouseDown", clickY);
            foreach (var delta in new[] { 8, -12, 25, -20 })
            {
                Mouse("OnMouseMove", clickY + delta);
                outline.DrawToBitmap(rendered, outline.ClientRectangle);
                Check(rendered.GetPixel(33, 33) == source.GetPixel(30, store.ViewTop + 30),
                    "nearby drag positions immediately reuse decoded source rows in both directions");
            }
            Mouse("OnMouseUp", clickY);
        }
        Leave();
        Check(store.ViewTop == 120 && outline.Region is { } rim && !rim.IsVisible(33, 93),
            "leaving the thumbnail uncovers the original page before sampling");
        type.GetField("_outline", CaptureMembers)!.SetValue(session, null);
        host.Offset = 160;
        Tick();
        Check(host.Captures == captures + 1 && store.Tail == 160, "scrolling after review appends the next original frame");
        type.GetField("_paused", CaptureMembers)!.SetValue(session, true);
        type.GetField("_outline", CaptureMembers)!.SetValue(session, outline);
        preview.UpdateImage(store, null);
        Mouse("OnMouseDown", preview.ImageBounds.Top + 2);
        Mouse("OnMouseMove", preview.ImageBounds.Bottom - 2);
        outline.DrawToBitmap(rendered, outline.ClientRectangle);
        Check(store.ViewTop == store.Tail && rendered.GetPixel(33, 93) == source.GetPixel(30, store.Tail + 90),
            "dragging past the current decode window immediately displays the target strip");
        Mouse("OnMouseMove", preview.ImageBounds.Top + 2);
        Mouse("OnMouseUp", preview.ImageBounds.Bottom - 2);
        WaitForReview();
        outline.DrawToBitmap(rendered, outline.ClientRectangle);
        Check(rendered.GetPixel(33, 93) == source.GetPixel(30, store.Tail + 90),
            "rapid direction changes settle on the last requested native viewport");
        void Wheel(int delta) => typeof(ScrollProgressPreview).GetMethod("OnMouseWheel", CaptureMembers)!
            .Invoke(preview, [new MouseEventArgs(MouseButtons.None, 0, clickX, clickY, delta)]);
        Wheel(60);
        Check(store.ViewTop == store.Tail - 10 && store.KeepTop == 0 && store.FollowsLatest,
            "a high-resolution wheel over the thumbnail navigates without trimming");
        Wheel(-120);
        Check(store.ViewTop == store.Tail, "wheel navigation stops at the last frame");
        Leave();
        Mouse("OnMouseDown", clickY);
        Mouse("OnMouseUp", clickY);
        Leave();
        WaitForReview(visible: false);
        Tick();
        Check(host.Captures == captures + 1 && store.ViewTop == store.Tail, "leaving review preserves an explicit pause");

        bool Key(Keys keys) => (bool)type.GetMethod("ProcessCmdKey", CaptureMembers)!
            .Invoke(session, [new Message(), keys])!;
        var gripY = preview.ImageBounds.Top - 4;
        Mouse("OnMouseDown", gripY);
        Wheel(-60);
        Wheel(-60);
        Check(store.KeepTop == 1, "two partial wheel deltas move the held top grip even away from its hit area");
        Mouse("OnMouseUp", gripY);
        Check(store.KeepTop == 1, "release keeps the wheel adjustment");
        Key(Keys.Up);
        Mouse("OnMouseDown", gripY);
        Mouse("OnMouseMove", gripY - 30);
        Wheel(-120);
        Mouse("OnMouseUp", gripY - 30);
        Check(store.KeepTop == 1, "wheel rebases after dragging beyond the top boundary");
        Key(Keys.Up);
        Mouse("OnMouseDown", gripY);
        Mouse("OnMouseUp", gripY);
        Check(Key(Keys.Down) && store.KeepTop == 1, "Down advances the selected top grip by one source row");
        Check(Key(Keys.Up) && store.KeepTop == 0, "Up restores the first row");
        WaitForReview();
        outline.DrawToBitmap(rendered, outline.ClientRectangle);
        Check(rendered.GetPixel(83, 7) == source.GetPixel(80, 4) && rendered.GetPixel(84, 7) == source.GetPixel(81, 4),
            "trim preview preserves native pixels across the old lens area");
        using (File.Open(store.Strips[0].Path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Key(Keys.Down);
            Tick();
            outline.DrawToBitmap(rendered, outline.ClientRectangle);
            Check(rendered.GetPixel(83, 3).ToArgb() == Color.Blue.ToArgb() &&
                rendered.GetPixel(83, 4) == source.GetPixel(80, 1),
                "the trim line marks the excluded side without covering the first retained pixel");
            Key(Keys.Up);
        }
        Leave();
        Key(Keys.Down);
        Check(store.KeepTop == 0 && outline.Region is not null, "leaving the thumbnail ends precision editing");
        gripY = preview.ImageBounds.Bottom + 4;
        Mouse("OnMouseDown", gripY);
        type.GetMethod("OnMouseWheel", CaptureMembers)!.Invoke(session,
            [new MouseEventArgs(MouseButtons.None, 0, 0, 0, 240)]);
        Check(store.KeepBottom == store.Height - 2, "wheel routed through the toolbar trims the held bottom grip");
        Wheel(-120);
        Mouse("OnMouseUp", gripY);
        Check(store.KeepBottom == store.Height - 1, "bottom grip retains signed wheel movement");
        Key(Keys.Down);
        Mouse("OnMouseDown", gripY);
        Mouse("OnMouseUp", gripY);
        Check(Key(Keys.Up) && store.KeepBottom == store.Height - 1, "Up trims one row from the bottom");
        Check(Key(Keys.Down) && store.FollowsLatest, "returning to the bottom restores automatic growth");
        Leave();
        WaitForReview(visible: false);
        type.GetField("_paused", CaptureMembers)!.SetValue(session, false);
        Descendants(session).OfType<ScrollToggle>().Single().Checked = true;
        Mouse("OnMouseDown", preview.ImageBounds.Top - 4);
        Leave();
        WaitForReview();
        Check(host.Captures == captures + 1 && host.Target.Steps == 0 && outline.Region is null,
            "a grip dragged outside the thumbnail keeps reviewing until release");
        Mouse("OnMouseUp", -5);
        Check(outline.Region is not null, "releasing a grip outside restores the original page");
        for (var i = 0; i < 4; i++) Tick();
        Check(host.Target.Steps == 1, "automatic capture resumes scrolling the original target after review");
    }

    private static void ProgressPreviewPaint()
    {
        var primary = new Rectangle(0, 0, 1920, 1040);
        var secondary = new Rectangle(-1600, -200, 1600, 1000);
        var leftScreenRegion = new Rectangle(-1200, 40, 1180, 700);
        var toolbarSize = new Size(584, 94);
        var controls = ScrollCaptureForm.ToolbarBounds(leftScreenRegion, toolbarSize, [primary, secondary]);
        Check(controls is { } local && secondary.Contains(local) && !local.IntersectsWith(leftScreenRegion),
            "scroll controls stay on the selected monitor even when the primary monitor is enumerated first");
        var thumbnail = ScrollProgressPreview.FindBounds(leftScreenRegion, controls!.Value, [primary, secondary], 144);
        Check(thumbnail is { } left && secondary.Contains(left) && left.Right < leftScreenRegion.Left,
            "a local left-side preview wins over a right-side preview on another monitor");
        var spanning = new Rectangle(-250, 180, 950, 480);
        var spanningBar = ScrollCaptureForm.ToolbarBounds(spanning, toolbarSize, [secondary, primary]);
        Check(spanningBar is { } main && primary.Contains(main) && !main.IntersectsWith(spanning),
            "the larger part of a spanning selection determines control placement");
        var fallback = ScrollCaptureForm.ToolbarBounds(secondary, toolbarSize, [secondary, primary]);
        Check(fallback is { } adjacent && primary.Contains(adjacent),
            "full-monitor selection can still use an adjacent monitor");
        var above = ScrollProgressPreview.FindBounds(new Rectangle(-1600, 160, 1600, 640),
            new Rectangle(-1600, -190, 584, 94), [primary, secondary], 144);
        Check(above is { } top && secondary.Contains(top) && top.Bottom <= 160,
            "the local slot above a full-width selection is preferred over a remote side slot");
        var wideArea = new Rectangle(0, 0, 1920, 1080);
        var wideRegion = new Rectangle(0, 160, 1920, 920);
        var toolbar = new Rectangle(0, 11, 876, 141);
        Check(ScrollProgressPreview.FindBounds(wideRegion, toolbar, [wideArea], 144) is null,
            "a wide capture keeps the live image clear while sampling");
        var pausedPreview = ScrollProgressPreview.FindBounds(wideRegion, toolbar, [wideArea], 144, paused: true);
        Check(pausedPreview is { } rect && wideRegion.Contains(rect) && !toolbar.IntersectsWith(rect),
            "a paused capture can use the right edge of the selection for the preview");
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
        var trimmedBottom = store.KeepBottom;
        var trimmedTop = store.KeepTop;
        var gripY = bounds.Top + (int)Math.Round(trimmedBottom * (double)bounds.Height / store.Height) + Px(5);
        void Wheel(int delta) => typeof(ScrollProgressPreview).GetMethod("OnMouseWheel", CaptureMembers)!
            .Invoke(preview, [new MouseEventArgs(MouseButtons.None, 0, markX, gripY, delta)]);
        Wheel(120);
        Check(store.KeepBottom == trimmedBottom - 1, "one wheel notch trims a single source row");
        Wheel(-120);
        Check(store.KeepBottom == trimmedBottom, "reverse wheel restores a source row");
        using var result = store.Build();
        Check(result.Height == store.KeepBottom - store.KeepTop && result.Width == 270 &&
            result.GetPixel(10, 0) == first.GetPixel(10, store.KeepTop) &&
            result.GetPixel(10, result.Height - 1) == next.GetPixel(10, store.KeepBottom - 201),
            "export uses the selected rows across a strip boundary without tint or scaling");
        using var footer = store.ReadRows(755, 780);
        Check(footer.GetPixel(20, 0).ToArgb() == Color.SlateGray.ToArgb(), "review can read a footer-only slice");
        Mouse("OnMouseDown", preview.ClientSize.Height - Px(15));
        Mouse("OnMouseUp", preview.ClientSize.Height - Px(15));
        Check(store.KeepBottom == store.Height && store.KeepTop == trimmedTop,
            "follow latest clears only the bottom lock");
        Check(store.Undo() && store.KeepBottom == 580 && store.ViewTop == 0, "undo clamps the viewport and trim");
        preview.UpdateImage(store, null);
        Check(preview.CapturedHeight == 580, "undo refreshes the overview");
    }

    private static void CropEditing()
    {
        var image = new Rectangle(20, 30, 1600, 1000);
        foreach (var ratio in new[] { Size.Empty, new Size(1, 1), new Size(16, 9), new Size(3, 7) })
        {
            var box = new CropSelection(image);
            box.SetRatio(ratio);
            var first = box.Bounds;
            foreach (var handle in Enumerable.Range(0, 8))
            foreach (var delta in new[] { -2000, -65, 0, 80, 2400 })
            {
                box.Resize(first, handle, delta, delta, false);
                var rect = box.Bounds;
                Check(image.Contains(rect) && rect.Width > 0 && rect.Height > 0, "all crop handles stay in bounds");
                if (!ratio.IsEmpty)
                    Check(Math.Abs(rect.Width * ratio.Height - rect.Height * ratio.Width) <= Math.Max(ratio.Width, ratio.Height),
                        "fixed ratio survives handle movement and rounding");
            }
        }
        using var input = new PluginImage(new Bitmap(960, 640));
        using (var g = Graphics.FromImage(input.Image))
        using (var gradient = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, 0), new Point(960, 640),
            Color.FromArgb(46, 159, 178), Color.FromArgb(44, 52, 115)))
        {
            g.FillRectangle(gradient, 0, 0, 960, 640);
            g.FillEllipse(Brushes.PeachPuff, 540, 110, 160, 160);
            g.FillPolygon(Brushes.DarkSlateBlue, new Point[] { new(0, 550), new(300, 175), new(550, 470), new(820, 270), new(960, 430), new(960, 640), new(0, 640) });
        }
        var settings = new AppSettings { DisplayLanguage = "zh-CN" };
        var output = Size.Empty;
        var host = new PluginHostServices(settings, (image, _) => output = image.Image.Size);
        using var form = host.CreatePreview(input, "山景.png");
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-20000, -20000);
        form.Show();
        Application.DoEvents();
        var bar = form.Controls.OfType<CropToolbar>().Single();
        var tools = form.Controls.OfType<ToolStrip>().Single();
        var view = form.Controls.OfType<ZoomImageViewport>().Single();
        void Key(Keys key) => typeof(PluginImagePreview).GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(form, [new Message(), key]);
        void Mouse(string method, Point p, int clicks = 1) => typeof(Control).GetMethod(method, CaptureMembers)!
            .Invoke(view, [new MouseEventArgs(MouseButtons.Left, clicks, p.X, p.Y, 0)]);
        void Drag(Point a, Point b)
        {
            Mouse("OnMouseDown", a);
            Mouse("OnMouseMove", b);
            Mouse("OnMouseUp", b);
        }
        view.SetZoom(2);
        view.AutoScrollPosition = new Point(150, 80);
        var initial = view.AutoScrollPosition;
        tools.Items["crop"]!.PerformClick();
        var crop = bar.Selection!;
        view.SetZoom(1);
        view.AutoScrollPosition = Point.Empty;
        var origin = view.ImageBounds.Location;
        Drag(origin + new Size(735, 418), origin + new Size(95, 58));
        Check(crop.Bounds == new Rectangle(95, 58, 640, 360), "draw a new crop from bottom right to top left");
        Drag(origin + new Size(350, 200), origin + new Size(365, 225));
        Check(crop.Bounds == new Rectangle(110, 83, 640, 360), "drag within crop to reposition");
        Key(Keys.Right); Key(Keys.Shift | Keys.Down);
        Check(crop.Bounds.Location == new Point(111, 93), "arrow keys nudge by one or ten source pixels");
        var beforeCancel = crop.Bounds;
        Mouse("OnMouseDown", origin + new Size(240, 200));
        Mouse("OnMouseMove", origin + new Size(280, 210));
        Key(Keys.Escape);
        Check(crop.Bounds == beforeCancel && bar.Visible, "Escape rolls back only the active crop drag");
        tools.Items["copy"]!.PerformClick();
        Check(output == crop.Bounds.Size && !tools.Items["undo"]!.Enabled, "pending crop copies selected pixels without committing");
        Key(Keys.Escape);
        Check(!bar.Visible && view.Zoom == 2 && view.AutoScrollPosition == initial && !tools.Items["undo"]!.Enabled,
            "cancel restores the previous view without changing history");
        tools.Items["crop"]!.PerformClick();
        crop = bar.Selection!;
        bar.Choose(CropToolbar.Original);
        Check(crop.Bounds.Size == input.Image.Size, "original aspect starts with full image");
        bar.Choose(CropToolbar.Custom);
        var widthField = (TextBox)bar.Controls.Find("crop-width", true).Single();
        var heightField = (TextBox)bar.Controls.Find("crop-height", true).Single();
        widthField.Text = "7"; heightField.Text = "5";
        Check(crop.Bounds.Size == new Size(896, 640), "custom seven by five ratio");
        ((Button)bar.Controls.OfType<FluentToolbarButton>().Single(b => b.IconId == "swap")).PerformClick();
        Check(crop.Bounds.Size == new Size(457, 640), "swap rotates aspect ratio");
        bar.Choose(7);
        Check(crop.Bounds.Size == new Size(960, 540), "16:9 preset fits source");
        var corner = crop.Project(view.ImageBounds).Location;
        Drag(corner, corner + new Size(160, 90));
        Check(crop.Bounds.Size == new Size(800, 450), "16:9 corner drag keeps the opposite corner anchored");
        Key(Keys.Left | Keys.Shift);
        CheckDockedRow(bar, "crop-ratio");
        using (AppTheme.Override(true)) CheckDockedRow(bar, "crop-dark");
        bar.Choose(CropToolbar.Pixels);
        widthField.Text = "0";
        Check(!bar.CanApply, "zero width rejected");
        widthField.Text = "961";
        Check(!bar.CanApply, "oversize crop rejected");
        widthField.Text = "720"; heightField.Text = "405";
        Check(crop.Bounds.Size == new Size(720, 405) && bar.CanApply, "exact pixel dimensions");
        Key(Keys.Enter);
        Check(!bar.Visible && form.Text.Contains("720 × 405"), "Enter accepts crop");
        tools.Items["undo"]!.PerformClick();
        Check(form.Text.Contains("960 × 640"), "undo restores both axes");
        tools.Items["redo"]!.PerformClick();
        Check(form.Text.Contains("720 × 405"), "redo restores both axes");
        tools.Items["crop"]!.PerformClick();
        bar.Choose(4);
        var square = bar.Selection!.Project(view.ImageBounds);
        Mouse("OnMouseDown", new Point(square.X + square.Width / 2, square.Y + square.Height / 2), 2);
        Check(!bar.Visible && form.Text.Contains("405 × 405"), "double click commits the nested crop");
        form.Close();
    }

    private static void PreviewEditing()
    {
        var artifacts = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "preview-ui-checks");
        using var input = new PluginImage(new Bitmap(800, 1400));
        var settings = new AppSettings { ToolbarButtonOrder = ["rect", "test/plugin", "translate"] };
        var sample = Color.Empty;
        var host = new PluginHostServices(settings, (image, _) => sample = image.Image.GetPixel(180, image.Image.Height == 1400 ? 240 : 220));
        using var form = host.CreatePreview(input, "测试 图.png");
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-20000, -20000);
        form.Show();
        Application.DoEvents();
        var view = Descendants(form).OfType<ZoomImageViewport>().Single();
        var tools = Descendants(form).OfType<ToolStrip>().Single();
        var options = Descendants(form).OfType<PreviewToolbar>().Single();
        ToolStripButton Button(string name) => (ToolStripButton)tools.Items[name]!;
        void Click(string name) => Button(name).PerformClick();
        void Mouse(Control control, string method, Point p) => typeof(Control).GetMethod(method, CaptureMembers)!
            .Invoke(control, [new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0)]);
        void Draw(int x, int y, int right, int bottom)
        {
            Point At(int a, int b) => new(view.ImageBounds.Left + a * 2, view.ImageBounds.Top + b * 2);
            Mouse(view, "OnMouseDown", At(x, y));
            Mouse(view, "OnMouseMove", At(right, bottom));
            Mouse(view, "OnMouseUp", At(right, bottom));
        }
        Check(tools.Items["test/plugin"] is null && tools.Items["translate"] is not null && view.ContextMenuStrip!.Items.Count == 2,
            "preview excludes plugins and keeps built-in translation even with custom F1 order");
        var main = tools.Bounds;
        Click("step");
        view.SetZoom(2);
        view.AutoScrollPosition = new Point(50, 300);
        Draw(180, 240, 180, 240);
        Draw(240, 240, 240, 240);
        var steps = (List<Shape>)typeof(PluginImagePreview).GetField("_shapes", CaptureMembers)!.GetValue(form)!;
        Check(steps is [StepShape { Number: 1 }, StepShape { Number: 2 }], "image viewer places consecutive steps");
        Click("copy");
        Check(sample.A > 0, "step is in the exported image");
        Click("undo"); Click("undo");
        Check(steps.Count == 0 || !Button("undo").Enabled, "viewer can undo both steps");
        Click("rect");
        Check(options.Height > 0 && options.Bar.MainBounds.Height == 0 && tools.Bounds == main && Button("rect").Checked,
            "only contextual options expand when selecting a tool");
        CheckDockedRow(options, "annotation");
        var fill = options.Bar.ItemBounds("fill").Location + new Size(5, 5);
        Mouse(options, "OnMouseDown", fill);
        Mouse(options, "OnMouseUp", fill);
        Check(options.Bar.Fill, "shared fill control responds to mouse");
        view.SetZoom(2);
        view.AutoScrollPosition = new Point(50, 300);
        Draw(150, 210, 210, 270);
        Click("copy");
        Check(sample.ToArgb() == AnnotationBar.Palette[3].ToArgb() && input.Image.GetPixel(180, 240).A == 0,
            "scrolled zoomed rectangle exports at original coordinates without writing the input");
        Draw(180, 240, 260, 240);
        Click("copy");
        Check(sample.A == 0, "move selection at manual zoom");
        Click("undo");
        Click("eraser");
        Draw(170, 240, 190, 240);
        Click("copy");
        Check(sample.A == 0, "eraser clears annotation only");
        Click("undo"); Click("copy");
        Check(sample.A == 255 && Button("redo").Enabled, "undo restores erased pixels");
        Click("redo"); Click("copy");
        Check(sample.A == 0 && !Button("redo").Enabled, "redo restores erasure");
        Click("undo"); Click("crop");
        Check(options.Height == 0 && Button("crop").Checked, "crop and tool settings do not stack");
        var cropBar = form.Controls.OfType<CropToolbar>().Single();
        CheckDockedRow(cropBar, "crop");
        view.SetZoom(1);
        view.AutoScrollPosition = Point.Empty;
        var corner = view.ImageBounds.Location;
        Mouse(view, "OnMouseDown", corner);
        Mouse(view, "OnMouseMove", corner + new Size(15, 20));
        Mouse(view, "OnMouseUp", corner + new Size(15, 20));
        Check(cropBar.Selection?.Bounds == new Rectangle(15, 20, 785, 1380), "crop top and left with corner handle");
        ((Button)cropBar.Controls["apply-crop"]!).PerformClick();
        Click("copy");
        Check(sample.A == 255 && form.Text.Contains("1380"), "crop and shapes share original image coordinates");
        Click("undo");
        Check(form.Text.Contains("1400"), "undo includes crop");
        Click("text");
        view.SetZoom(2);
        view.AutoScrollPosition = new Point(50, 300);
        Draw(120, 200, 120, 200);
        var text = form.Controls.OfType<TextBox>().Single();
        text.Text = "SnipLite";
        typeof(Control).GetMethod("OnMouseEnter", CaptureMembers)!.Invoke(view, [EventArgs.Empty]);
        Check(text.Focused, "hovering the viewport preserves text entry focus");
        Click("copy");
        Check(text.IsDisposed && !Button("redo").Enabled, "output commits text and clears redo");
        form.Size = form.MinimumSize;
        Application.DoEvents();
        using var theme = AppTheme.Override(true);
        tools.OverflowButton.ShowDropDown();
        Application.DoEvents();
        var popup = tools.OverflowButton.DropDown;
        Check(popup.Visible && Button("eraser").IsOnOverflow && popup.ClientRectangle.Contains(Button("eraser").Bounds),
            "narrow toolbar exposes working overflow actions");
        using var snapshot = new Bitmap(popup.Width, popup.Height);
        popup.DrawToBitmap(snapshot, popup.ClientRectangle);
        snapshot.Save(Path.Combine(artifacts, "overflow.png"));
        Click("eraser");
        tools.OverflowButton.HideDropDown();
        Check(options.Bar.Tool == ToolKind.Eraser && Button("eraser").Checked, "overflow button selects its tool");
        Click("image-reset"); Click("copy");
        Check(sample.A == 0 && !Button("image-reset").Enabled, "restore original clears annotations");
        form.Close();
    }

    private static void CheckDockedRow(Control row, string name)
    {
        Check(row.Left == 0 && row.Width == row.Parent!.ClientSize.Width, name + " spans the preview");
        using var snapshot = new Bitmap(row.Width, row.Height);
        row.DrawToBitmap(snapshot, row.ClientRectangle);
        foreach (var x in new[] { 0, snapshot.Width - 1 })
        {
            Check(snapshot.GetPixel(x, 0).ToArgb() == AppTheme.Current.Border.ToArgb() &&
                snapshot.GetPixel(x, snapshot.Height - 1).ToArgb() == AppTheme.Current.Border.ToArgb() &&
                snapshot.GetPixel(x, snapshot.Height / 2).ToArgb() == AppTheme.Current.Window.ToArgb(),
                name + " has square edges and continuous separators");
        }
        var form = row.FindForm()!;
        using var image = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
        image.Save(Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "preview-ui-checks", $"row-{name}.png"));
    }

    private static void PreviewRecognition()
    {
        var host = new PluginHostServices(new AppSettings(), (_, _) => { });
        void Recognize(PluginImage input, string action, Func<AnnotationBar, bool> valid)
        {
            using var form = host.CreatePreview(input);
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-20000, -20000);
            form.Show();
            var tools = Descendants(form).OfType<ToolStrip>().Single();
            var options = Descendants(form).OfType<PreviewToolbar>().Single();
            tools.Items[action]!.PerformClick();
            var deadline = Environment.TickCount64 + 30000;
            var field = typeof(PluginImagePreview).GetField("_recognition", CaptureMembers)!;
            while (field.GetValue(form) != null && Environment.TickCount64 < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
            Check(valid(options.Bar) && options.Height > 0, $"preview {action} result: {options.Bar.Status}");
            var view = Descendants(form).OfType<ZoomImageViewport>().Single();
            var name = action == "qr" && !options.Bar.ResultCopyVisible ? "empty" : action;
            CheckDockedRow(options, name);
            using (AppTheme.Override(true)) CheckDockedRow(options, name + "-dark");
            form.Size = form.MinimumSize;
            Application.DoEvents();
            CheckDockedRow(options, name + "-small");
            var close = options.Bar.ItemBounds("close");
            var copy = options.Bar.ItemBounds(action == "ocr" ? "ocrtextcopy" : "resultcopy");
            Check(options.Bar.MessageBounds == options.ClientRectangle && options.Bottom == view.Top &&
                close.Width > 0 && close.Left > copy.Right && options.ClientRectangle.Contains(close),
                "status fills the row without overlapping the image or actions");
            if (name == "empty")
            {
                foreach (var method in new[] { "OnMouseDown", "OnMouseUp" })
                    typeof(Control).GetMethod(method, CaptureMembers)!.Invoke(options,
                        [new MouseEventArgs(MouseButtons.Left, 1, close.Left + 5, close.Top + 5, 0)]);
                Check(options.Height == 0 && tools.Bottom == view.Top, "close restores the image area after an empty scan");
            }
            tools.Items["rect"]!.PerformClick();
            Check(options.Bar.Status.Length == 0 && !options.Bar.OcrMode, "tool switch clears recognition results");
            form.Close();
        }
        foreach (var format in new[] { ZXing.BarcodeFormat.QR_CODE, ZXing.BarcodeFormat.CODE_128 })
        {
            var writer = new ZXing.Windows.Compatibility.BarcodeWriter { Format = format,
                Options = new ZXing.Common.EncodingOptions { Width = 500, Height = 300, Margin = 12 } };
            using var code = new PluginImage(writer.Write("SnipLite123"));
            Recognize(code, "qr", bar => bar.ResultCopyVisible && bar.Status == "SnipLite123" &&
                bar.MessageBounds.Contains(bar.ItemBounds("resultcopy")));
        }
        using var page = new PluginImage(new Bitmap(720, 4600));
        using (var g = Graphics.FromImage(page.Image))
        using (var font = new Font("Arial", 42, GraphicsUnit.Pixel))
        {
            g.Clear(Color.White);
            g.DrawString("Sample text 123", font, Brushes.Black, 40, 130);
            g.DrawString("Sample text 456", font, Brushes.Black, 40, 4010);
        }
        Recognize(page, "ocr", bar => bar.OcrMode && bar.OcrCopyVisible &&
            bar.MessageBounds.Contains(bar.ItemBounds("ocrtextcopy")));
        using (var closing = host.CreatePreview(page))
        {
            closing.StartPosition = FormStartPosition.Manual;
            closing.Location = new Point(-20000, -20000);
            closing.Show();
            var running = (Task)typeof(PluginImagePreview).GetMethod("RecognizeAsync", CaptureMembers)!.Invoke(closing, [true])!;
            closing.Close();
            var deadline = Environment.TickCount64 + 10000;
            while (!running.IsCompleted && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(5); }
            Check(running.IsCompletedSuccessfully && page.Image.GetPixel(0, 0).ToArgb() == Color.White.ToArgb(),
                "closing long-image OCR cancels tile reads and preserves the caller's image");
        }
        using var blank = new PluginImage(new Bitmap(640, 420));
        Recognize(blank, "qr", bar => !bar.ResultCopyVisible && bar.Status.Length > 0);
    }

    private sealed class PreviewTranslator : ITranslationProvider
    {
        public int Calls;
        public Task<TranslationResult> TranslateAsync(string text, string source, string target, CancellationToken cancellationToken,
            Action? beforeChunk = null)
        {
            Calls++;
            return Task.FromResult(new TranslationResult("示例译文", "en"));
        }
    }

    private static void PreviewTranslation()
    {
        var settings = new AppSettings { DisplayLanguage = "zh-CN" };
        using var input = new PluginImage(new Bitmap(720, 4600));
        using (var g = Graphics.FromImage(input.Image))
        using (var font = new Font("Arial", 42, GraphicsUnit.Pixel))
        {
            g.Clear(Color.White);
            g.DrawString("Sample text 123", font, Brushes.Black, 40, 130);
            g.DrawString("Sample text 456", font, Brushes.Black, 40, 4010);
        }
        var translator = new PreviewTranslator();
        var marked = false;
        var host = new PluginHostServices(settings, (_, _) => { });
        var changed = false;
        using var form = new PluginImagePreview(input, settings, (output, _) =>
        {
            marked = output.Image.GetPixel(500, 155).ToArgb() != Color.White.ToArgb();
            changed = false;
            for (var y = 120; y < 200 && !changed; y++)
            for (var x = 40; x < 410; x++)
                if (input.Image.GetPixel(x, y) != output.Image.GetPixel(x, y)) { changed = true; break; }
        }, host, translationProvider: translator)
        { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        form.Show();
        var tools = Descendants(form).OfType<ToolStrip>().Single();
        var view = Descendants(form).OfType<ZoomImageViewport>().Single();
        var button = (ToolStripButton)tools.Items["translate"]!;
        button.PerformClick();
        var panel = form.Controls.OfType<TranslationPanel>().Single();
        var deadline = Environment.TickCount64 + 30000;
        while (panel.ResultText.Length == 0 && Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }
        Check(button.Checked && panel.Visible && translator.Calls == 2 && panel.ResultText.Contains("示例译文"),
            "preview translates both OCR segments with the shared translation panel");
        Check(tools.Bottom == panel.Top && panel.Bottom == view.Top, "translation row stays between the command row and image");
        CheckDockedRow(panel, "translation");
        using (AppTheme.Override(true)) CheckDockedRow(panel, "translation-dark");
        tools.Items["copy"]!.PerformClick();
        Check(changed, "export includes the visible translation layer");
        var compare = panel.Controls.OfType<FluentToolbarButton>().Single(b => b.Tag is "对照");
        compare.PerformClick();
        Application.DoEvents();
        var reader = form.Controls.OfType<TranslationComparison>().Single();
        Check(form.OwnedForms.Length == 0 && view.Bounds.Contains(reader.Bounds) && !panel.Bounds.IntersectsWith(reader.Bounds),
            "comparison is embedded in the image viewport below its toolbar");
        tools.Items["copy"]!.PerformClick();
        Check(!changed, "comparison keeps the original image and does not export the reader");
        typeof(PluginImagePreview).GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(form, [new Message(), Keys.Escape]);
        Check(!reader.Visible && panel.Comparing && panel.Visible && !compare.Selected, "Escape folds comparison without changing mode");
        tools.Items["copy"]!.PerformClick();
        Check(!changed, "folding comparison still exports original");
        var inline = panel.Controls.OfType<FluentToolbarButton>().Single(b => b.Tag is "原位翻译");
        inline.PerformClick();
        tools.Items["copy"]!.PerformClick();
        Check(changed, "leaving comparison restores the inline translation layer");
        using (var snapshot = new Bitmap(form.Width, form.Height))
        {
            form.DrawToBitmap(snapshot, new Rectangle(Point.Empty, form.Size));
            snapshot.Save(Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "preview-ui-checks", "translation.png"));
        }
        void Press(string name) => typeof(FluentToolbarButton).GetMethod(name, CaptureMembers)!.Invoke(inline,
            [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
        var session = (ImageTranslation)typeof(PluginImagePreview).GetField("_translation", CaptureMembers)!.GetValue(form)!;
        var layer = session.DisplayLayer;
        Check(layer is not null, "in-place mode has a rendered translation");
        Press("OnMouseDown");
        Check(panel.ShowOriginal && session.DisplayLayer is null && session.Layer == layer,
            "holding inline temporarily hides only the displayed translation");
        Press("OnMouseUp");
        Check(!panel.ShowOriginal && session.DisplayLayer == layer && translator.Calls == 2,
            "release restores the same rendered translation without a new request");
        Press("OnMouseDown");
        inline.Capture = false;
        Check(!panel.ShowOriginal, "lost capture ends original preview");
        CheckPreviewAnnotations(form, tools, view, panel, session, () => (changed, marked));
        Check(translator.Calls == 2, "annotation edits reuse the existing translation");
        form.Size = form.MinimumSize;
        Application.DoEvents();
        Check(panel.Controls.Cast<Control>().All(c => panel.ClientRectangle.Contains(c.Bounds)), "narrow translation panel fits");
        CheckDockedRow(panel, "translation-small");
        panel.Controls.OfType<FluentToolbarButton>().Single(b => b.IconId == "close").PerformClick();
        Check(!button.Checked && !panel.Visible && tools.Bottom == view.Top, "closing translation reclaims the options row");
        tools.Items["step"]!.PerformClick();
        button.PerformClick();
        Check(panel.Visible && button.Checked && ((ToolStripButton)tools.Items["step"]!).Checked,
            "starting translation keeps the current annotation tool");
        deadline = Environment.TickCount64 + 30000;
        while (panel.ResultText.Length == 0 && Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }
        Check(panel.ResultText.Contains("示例译文") && translator.Calls == 2,
            "reopening the actual image preview reuses both OCR segments without a new translation");
        tools.Items["pen"]!.PerformClick();
        Check(panel.Visible && button.Checked, "switching tools keeps pending translation");
        button.PerformClick();
        Check(!panel.Visible && ((ToolStripButton)tools.Items["pen"]!).Checked, "translation closes independently");
        form.Close();
    }

    private static void OpenWithSettings()
    {
        var branch = @"Software\SnipLite.Tests." + Guid.NewGuid().ToString("N");
        var user = Microsoft.Win32.Registry.CurrentUser;
        try
        {
            using var root = user.CreateSubKey(branch);
            const string exe = @"D:\便携 应用\SnipLite.exe";
            const string classes = @"Software\Classes\";
            using var png = root.CreateSubKey(classes + ".png");
            png.SetValue("", "Other.Viewer");
            using var options = png.CreateSubKey("OpenWithProgids");
            options.SetValue("Other.Viewer", "");
            var association = new ImageOpenWith(root, exe);
            using var form = new PreferencesForm(new AppSettings { DisplayLanguage = "zh-CN" }, openWith: association)
                { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
            form.Show();
            Application.DoEvents();
            var toggle = Descendants(form).OfType<FluentToggle>().Single(t => t.Text.Contains("打开方式"));
            Check(!toggle.Checked && !association.Enabled, "portable image association is initially opt-in");
            toggle.Checked = true;
            Check(association.Enabled && new ImageOpenWith(root, exe).Enabled, "open with enabled state is read from the registry");
            using (var command = root.OpenSubKey(classes + @"SnipLite.Image\shell\open\command"))
                Check(command?.GetValue("") as string == $"\"{exe}\" --open \"%1\"", "correctly quoted portable path and image argument");
            foreach (var ext in ImageOpen.Extensions)
            {
                using var list = root.OpenSubKey(classes + ext + @"\OpenWithProgids");
                Check(list?.GetValue("SnipLite.Image") is string, "registered " + ext);
            }
            using (var image = new Bitmap(toggle.Parent!.Width, toggle.Parent.Height))
            {
                toggle.Parent.DrawToBitmap(image, toggle.Parent.ClientRectangle);
                image.Save(Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "preview-ui-checks", "open-with.png"));
            }
            toggle.Checked = false;
            Check(!association.Enabled && root.OpenSubKey(classes + "SnipLite.Image") is null &&
                options.GetValue("SnipLite.Image") is null && options.GetValue("Other.Viewer") is string &&
                png.GetValue("") as string == "Other.Viewer", "disable removes only SnipLite entries and preserves default");
            var moved = new ImageOpenWith(root, @"E:\SnipLite.exe");
            Check(association.TrySet(true) && moved.TrySet(true) && !association.Enabled &&
                association.TrySet(false) && moved.Enabled, "moving portable copy rebinds without stale instance removing it");
            png.SetValue("", "SnipLite.Image");
            Check(moved.TrySet(false) && !moved.Enabled && png.GetValue("") as string == "SnipLite.Image" &&
                options.GetValue("SnipLite.Image") is null, "remove suggestions without changing an explicit default");
            using var retained = root.OpenSubKey(classes + @"SnipLite.Image\shell\open\command");
            Check(retained?.GetValue("") is string, "explicit default keeps its launch command");
            form.Close();
        }
        finally { user.DeleteSubKeyTree(branch, throwOnMissingSubKey: false); }
    }

    private static void OpenImageFiles()
    {
        var directory = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "preview-ui-checks");
        var path = Path.Combine(directory, "透明 图片.PNG");
        var jpeg = Path.Combine(directory, "photo.jpeg");
        using var source = new Bitmap(18, 24);
        source.SetPixel(5, 6, Color.FromArgb(128, 10, 20, 30));
        source.Save(path, ImageFormat.Png);
        source.Save(jpeg, ImageFormat.Jpeg);
        Check(ImageOpen.Argument(["--open", path]) == path && ImageOpen.Argument([jpeg]) == jpeg &&
            ImageOpen.Argument(["--capture"]) is null, "Explorer and direct arguments preserve paths");
        using var decoded = ImageOpen.Load(path);
        using var photo = ImageOpen.Load(jpeg);
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Check(decoded.GetPixel(5, 6).A == 128 && photo.Size == source.Size, "decoding preserves PNG alpha and releases files");
        var invalid = Path.Combine(directory, "invalid.png");
        File.WriteAllText(invalid, "invalid");
        var rejected = false;
        try { using var _ = ImageOpen.Load(invalid); }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException) { rejected = true; }
        Check(rejected, "reject malformed images");
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var name = "SnipLite.Check." + Guid.NewGuid().ToString("N");
        var received = new List<string>();
        var server = ImageOpen.ListenAsync(received.Add, lifetime.Token, name);
        foreach (var file in new[] { path, jpeg, path })
            Check(ImageOpen.ForwardAsync(file, name).GetAwaiter().GetResult(), "forward path to existing instance");
        lifetime.Cancel();
        server.GetAwaiter().GetResult();
        Check(received.SequenceEqual([path, jpeg, path]), "forwarding preserves Unicode and repeated paths");
    }

    private static void PluginDownloadDialog()
    {
        var directory = Path.Combine(Path.GetDirectoryName(ScrollPluginRoot())!, "preview-ui-checks");
        using var plugins = new PluginManager(new FakeHost(), () => true, Path.Combine(directory, "settings.json"));
        plugins.Discover(ScrollPluginRoot());
        var manifest = plugins.Records.Single().Manifest!;
        var update = new CatalogPlugin(manifest.Id, manifest.Name, "长截图", "SnipLite", "", "", "1.2.3", 1, "0.1.0",
            "any", new Uri("https://example.invalid/test.zip"), "");
        using var owner = new PreferencesForm(new AppSettings())
            { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
        owner.Show();
        foreach (var dark in new[] { false, true })
        foreach (var entry in new[] { update, null })
        {
            using var theme = AppTheme.Override(dark);
            owner.BeginInvoke(() =>
            {
                var dialog = Application.OpenForms.OfType<FluentDialog>().Single();
                try
                {
                    if (entry is null)
                    {
                        dialog.AcceptButton!.PerformClick();
                        Check(Descendants(dialog).OfType<Label>().Any(label => label.Visible && label.AccessibleRole == AccessibleRole.Alert),
                            "empty plugin URL reports inline error");
                    }
                    else Check(Descendants(dialog).OfType<FluentCard>().Single().Controls.OfType<Label>()
                        .Any(l => l.Text.Contains(manifest.Version) && l.Text.Contains(entry.Version)), "plugin card shows update versions");
                    foreach (var button in Descendants(dialog).OfType<FluentButton>())
                        Check(button.Parent!.ClientRectangle.Contains(button.Bounds), "plugin dialog buttons fit");
                    using var image = new Bitmap(dialog.Width, dialog.Height);
                    dialog.DrawToBitmap(image, dialog.ClientRectangle);
                    image.Save(Path.Combine(directory, $"download-{dark}-{entry is null}.png"));
                }
                finally { dialog.CancelButton!.PerformClick(); }
            });
            var result = typeof(PreferencesForm).GetMethod("DownloadPlugin", CaptureMembers)!.Invoke(owner, [plugins, entry]);
            Check(result is false, "cancel closes without installing");
        }
        owner.Close();
    }

    private static void PreviewForeground()
    {
        using var input = new PluginImage(new Bitmap(64, 400));
        var settings = new AppSettings();
        var host = new PluginHostServices(settings, (_, _) => { });
        using var preview = new PluginImagePreview(input, settings, (_, _) => { }, host)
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
                        new[] { "copy", "save", "fit-width", "fit-image", "actual", "zoom-out", "zoom-in",
                            "crop", "image-reset", "rect", "ellipse", "arrow", "step", "pen", "marker", "mosaic",
                            "text", "eraser", "undo", "redo", "ocr", "translate", "qr", "pin" }) &&
                    actions.All(button => button.Placement == ToolStripItemPlacement.Main && button.Bounds.Top == actions[0].Bounds.Top) &&
                    Descendants(preview).OfType<PreviewToolbar>().Single().Height == 0 &&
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
        Check(iconsFit, "the shared preview shows accessible icon buttons without overflow");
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
                using (var form = new PluginImagePreview(input, settings, (image, pin) => published.Add((image.Image.Size, pin)), host)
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
                    var bar = form.Controls.OfType<CropToolbar>().Single();
                    bar.Choose(CropToolbar.Pixels);
                    bar.Controls.Find("crop-height", true).Single().Text = "5700";
                    Check(bar.CanApply && bar.Selection!.Bounds.Height == 5700, "pixel height input updates crop dimensions");
                    ((Button)bar.Controls["apply-crop"]!).PerformClick();
                    Button("copy").PerformClick();
                    Check(published.Last() == (new Size(800, 5700), false), $"crop exports pixel dimensions independently of zoom: {published.Last()}, {bar.Selection?.Bounds}, {form.Text}");
                    Check(input.Image.Size == new Size(800, 6000), "preview crop leaves borrowed source intact");
                    Button("fit-width").PerformClick(); Application.DoEvents();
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
                        foreach (var item in tools.Items.OfType<ToolStripButton>())
                            Check(item.Placement == ToolStripItemPlacement.Main ? tools.ClientRectangle.Contains(item.Bounds)
                                : small && item.IsOnOverflow, "preview toolbar actions fit the row or remain accessible in overflow");
                        Check(tools.OverflowButton.Visible == small, "only narrow previews need overflow");
                        Check(!view.Bounds.IntersectsWith(tools.Bounds), "preview toolbar leaves image viewport clear");
                            using var snapshot = new Bitmap(form.Width, form.Height);
                        form.DrawToBitmap(snapshot, new Rectangle(Point.Empty, form.Size));
                        snapshot.Save(Path.Combine(artifacts, $"preview-{language}-{(dark ? "dark" : "light")}-{(small ? "small" : "normal")}.png"));
                        MenuItem("crop").PerformClick(); Application.DoEvents();
                        var cropPanel = form.Controls.OfType<CropToolbar>().Single();
                        cropPanel.Choose(CropToolbar.Custom);
                        Application.DoEvents();
                        var frame = cropPanel.Selection!.Project(view.ImageBounds);
                        Check(view.ClientRectangle.Contains(frame) && frame.Height > 60, "narrow long image auto-frames the selected crop");
                        if (small)
                        {
                            var start = view.AutoScrollPosition;
                            var cx = frame.X + frame.Width / 2;
                            typeof(Control).GetMethod("OnMouseDown", flags)!.Invoke(view, [new MouseEventArgs(MouseButtons.Left, 1, cx, frame.Y + frame.Height / 2, 0)]);
                            typeof(Control).GetMethod("OnMouseMove", flags)!.Invoke(view, [new MouseEventArgs(MouseButtons.Left, 0, cx, view.ClientSize.Height - 1, 0)]);
                            typeof(PluginImagePreview).GetMethod("ScrollCrop", flags)!.Invoke(form, null);
                            Check(view.AutoScrollPosition.Y < start.Y, "moving crop to the lower edge scrolls a long image");
                            typeof(Control).GetMethod("OnMouseUp", flags)!.Invoke(view, [new MouseEventArgs(MouseButtons.Left, 1, cx, view.ClientSize.Height - 1, 0)]);
                            cropPanel.Choose(CropToolbar.Custom);
                        }
                        Check(cropPanel.Visible && !cropPanel.Bounds.IntersectsWith(view.Bounds), "crop panel reserves space above image");
                        foreach (Control control in cropPanel.Controls) Check(cropPanel.ClientRectangle.Contains(control.Bounds), "crop editors fit narrow preview");
                        var cropButton = (FluentButton)cropPanel.Controls["apply-crop"]!;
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

    private static void AnnotationFlow()
    {
        var work = Screen.PrimaryScreen!.WorkingArea;
        var desktop = new Rectangle(work.Right - 1050, work.Bottom - 700, 1700, 1100);
        var localWork = new Rectangle(0, 0, 1050, 700);
        using (var overlay = new CaptureForm(desktop, CaptureMode.Snip, new AppSettings
        {
            DetectWindows = false, DetectElements = false, ShowCrosshair = false, CopyAfterCapture = false
        }))
        {
            var capture = typeof(CaptureForm);
            capture.GetField("_selection", CaptureMembers)!.SetValue(overlay, new Rectangle(810, 550, 200, 100));
            capture.GetField("_hasSelection", CaptureMembers)!.SetValue(overlay, true);
            var toolbar = (AnnotationBar)capture.GetField("_bar", CaptureMembers)!.GetValue(overlay)!;
            toolbar.Tool = ToolKind.Rectangle;
            toolbar.Scale = 1.5f;
            using var surface = new Bitmap(desktop.Width, desktop.Height);
            using var graphics = Graphics.FromImage(surface);
            using var paint = new PaintEventArgs(graphics, new Rectangle(Point.Empty, desktop.Size));
            capture.GetMethod("OnPaint", CaptureMembers)!.Invoke(overlay, [paint]);
            Check(localWork.Contains(toolbar.Bounds) && toolbar.Bounds.Bottom <= 550,
                "toolbar and options stay above the bottom-right selection on its own monitor");
            Check(toolbar.Items.All(item => toolbar.HitTest(item.Rect.Location) == item.Id),
                "monitor-relative placement keeps hit targets aligned");
        }
        var viewport = new Rectangle(0, 0, 800, 600);
        using var form = new CaptureForm(viewport, CaptureMode.Snip, new AppSettings
        {
            DetectWindows = false, DetectElements = false, ShowCrosshair = false,
            CopyAfterCapture = false, AutoMagnifier = false
        });
        var type = typeof(CaptureForm);
        T Field<T>(string name) => (T)type.GetField(name, CaptureMembers)!.GetValue(form)!;
        void Mouse(string method, int x, int y) => type.GetMethod(method, CaptureMembers)!
            .Invoke(form, [new MouseEventArgs(MouseButtons.Left, 1, x, y, 0)]);
        void Key(Keys keys) => type.GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(form, [new Message(), keys]);
        void Drag(int x, int y, int endX, int endY)
        {
            Mouse("OnMouseDown", x, y);
            Mouse("OnMouseMove", endX, endY);
            Mouse("OnMouseUp", endX, endY);
        }
        var shapes = Field<List<Shape>>("_shapes");
        var bar = Field<AnnotationBar>("_bar");
        var original = new Rectangle(200, 200, 300, 200);
        bool Original() => Field<Rectangle>("_selection") == original && shapes is [ArrowShape];
        Drag(200, 200, 500, 400);
        Key(Keys.N);
        Drag(245, 245, 245, 245);
        Drag(350, 300, 350, 300);
        Check(shapes is [StepShape { Number: 1 }, StepShape { Number: 2 }], "F1 click places consecutive steps");
        Key(Keys.Control | Keys.Z);
        Check(shapes is [StepShape { Number: 1 }], "undo removes one step");
        Key(Keys.Control | Keys.Y);
        Check(shapes is [StepShape { Number: 1 }, StepShape { Number: 2 }], "redo restores the step number");
        Key(Keys.Control | Keys.Z);
        Key(Keys.Control | Keys.Z);
        Key(Keys.A);
        Drag(245, 245, 340, 330);
        Check(Original(), "draw an arrow in the initial selection");
        Drag(200, 200, 560, 480);
        Check(Field<Rectangle>("_selection") == new Rectangle(499, 399, 1, 1),
            "dragging the top left beyond the opposite corner keeps the bottom right fixed");
        Key(Keys.Control | Keys.Z);
        Check(Original(), "undo a resize to the minimum selection");
        Drag(40, 40, 56, 90);
        Drag(48, 40, 60, 30);
        Check(Field<Rectangle>("_selection") == new Rectangle(40, 30, 16, 60),
            "the nearest top-middle grip wins when hit areas overlap");
        Key(Keys.Control | Keys.Z);
        Key(Keys.Control | Keys.Z);
        Check(Original(), "undo narrow selection and resize");
        Drag(0, 120, 160, 240);
        Key(Keys.R);
        var insideEdge = 2 + (int)Math.Round(8 * form.DeviceDpi / 96f) - 1;
        Drag(insideEdge, 180, insideEdge + 20, 200);
        Check(Field<Rectangle>("_selection") == new Rectangle(20, 120, 140, 120) && shapes.Count == 0,
            "the visible inside edge of a screen-clamped grip resizes instead of drawing");
        Key(Keys.Control | Keys.Z);
        Key(Keys.Control | Keys.Z);
        Check(Original(), "undo a screen-edge resize and replacement");
        Key(Keys.A);
        Drag(40, 40, 40, 40);
        Check(Original() && bar.Tool == ToolKind.Arrow, "outside click preserves the annotation and tool");
        Drag(40, 40, 43, 43);
        Check(Original(), "pointer jitter does not replace the selection");
        Mouse("OnMouseDown", 40, 40);
        Mouse("OnMouseMove", 120, 100);
        form.Capture = false;
        Check(Original(), "lost capture rolls back re-selection");
        Mouse("OnMouseDown", 40, 40);
        Mouse("OnMouseMove", 120, 100);
        Key(Keys.Escape);
        Mouse("OnMouseUp", 120, 100);
        Check(Original(), "Escape cancels only re-selection");
        Drag(40, 40, 120, 100);
        Check(Field<Rectangle>("_selection") == new Rectangle(40, 40, 80, 60) && shapes.Count == 0,
            "valid replacement starts a clean annotation layer");
        Key(Keys.Control | Keys.Z);
        Check(Original(), "one undo restores both the selection and arrow");
        Key(Keys.Control | Keys.Z);
        Check(shapes.Count == 0, "the preceding edit is still undoable");
        Key(Keys.Control | Keys.Y);
        Drag(40, 40, 41, 41);
        Key(Keys.Control | Keys.Shift | Keys.Z);
        Check(Field<Rectangle>("_selection").Left == 40 && shapes.Count == 0, "jitter preserves redo");
        Key(Keys.Control | Keys.Z);
        foreach (var tool in new[] { ToolKind.Rectangle, ToolKind.Pen, ToolKind.Text })
        {
            bar.Tool = tool;
            foreach (var x in new[] { 200, 350, 500 })
            foreach (var y in new[] { 200, 300, 400 })
            {
                if (x == 350 && y == 300) continue;
                Drag(x, y, x + 15, y + 15);
                Check(Field<Rectangle>("_selection") != original && shapes is [ArrowShape],
                    $"{tool} must resize the selection at {x},{y}");
                Key(Keys.Control | Keys.Z);
                Check(Original(), "undo resize preserves drawing");
            }
        }
        bar.Tool = ToolKind.None;
        Drag(420, 350, 440, 370);
        Check(Field<Rectangle>("_selection") == new Rectangle(220, 220, 300, 200), "move selection");
        Key(Keys.Control | Keys.Z);
        Check(Original(), "undo move");
        Key(Keys.Control | Keys.A);
        Check(Field<Rectangle>("_selection") == viewport && shapes is [ArrowShape], "select all keeps arrows");
        Key(Keys.Control | Keys.Z);
        Check(Original(), "undo select all");
        type.GetMethod("ShowInlineQr", CaptureMembers)!.Invoke(form, [null]);
        Key(Keys.R);
        Check(bar.Status.Length == 0, "switching to drawing dismisses a failed scan");
        Mouse("OnMouseDown", 200, 200);
        Mouse("OnMouseMove", 160, 160);
        form.Capture = false;
        Check(Original(), "interrupted resize restores the original crop");
        bar.Fill = true;
        bar.Color = Color.Magenta;
        Drag(250, 320, 310, 370);
        Key(Keys.Control | Keys.Y);
        Check(shapes is [ArrowShape, RectShape], "new drawing invalidates redo");
        Drag(270, 340, 290, 320);
        Check(shapes[1] is RectShape moved && moved.Rect.Location == new Point(270, 300), "move the rectangle");
        Key(Keys.Delete);
        Check(Original(), "delete only the selected rectangle");
        Key(Keys.Control | Keys.Z);
        Key(Keys.Control | Keys.Z);
        Check(shapes[1] is RectShape restored && restored.Rect.Location == new Point(250, 320),
            "undo deletion and movement independently");
        Key(Keys.P);
        Mouse("OnMouseDown", 380, 255);
        Mouse("OnMouseMove", 425, 305);
        Key(Keys.Escape);
        Mouse("OnMouseUp", 435, 310);
        Check(shapes.Count == 2 && bar.Tool == ToolKind.Pen, "Escape cancels just the stroke");
        Key(Keys.A);
        Mouse("OnMouseDown", 380, 255);
        Mouse("OnMouseMove", 425, 305);
        Mouse("OnMouseUp", 435, 310);
        Check(shapes[^1] is ArrowShape arrow && arrow.End == new Point(435, 310),
            "the released endpoint wins over the previous mouse move");
        Key(Keys.Control | Keys.Z);

        var settings = Field<AppSettings>("_settings");
        var folder = Directory.CreateTempSubdirectory("SnipLite-output-");
        var notifications = Toast.Preferences;
        try
        {
            Toast.Configure(new AppSettings { ShowToast = false });
            settings.SoundOnSave = false;
            settings.CloseCaptureAfterSave = false; // Keep editing after Ctrl+Shift+S to exercise retry via Enter.
            settings.AutoSave = true;
            settings.SaveDirectory = Path.Combine(folder.FullName, "blocked");
            File.WriteAllText(settings.SaveDirectory, "file in place of directory");
            settings.QuickSaveDirectory = folder.FullName;
            var tray = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(TrayContext));
            typeof(TrayContext).GetField("_settings", CaptureMembers)!.SetValue(tray, settings);
            var history = new CaptureHistory();
            settings.HistoryImageLimit = 5;
            typeof(TrayContext).GetField("_history", CaptureMembers)!.SetValue(tray, history);
            form.OutputRequested += result => (bool)typeof(TrayContext).GetMethod("HandleResult", CaptureMembers)!
                .Invoke(tray, [result])!;
            Key(Keys.Control | Keys.Shift | Keys.S);
            Check(folder.GetFiles("*.png").Length == 1, "failed auto-save does not block quick save");
            using var saved = new Bitmap(folder.GetFiles("*.png").Single().FullName);
            Check(saved.Size == original.Size && saved.GetPixel(80, 145).ToArgb() == Color.Magenta.ToArgb(),
                "output includes the last rectangle at the correct crop offset");
            settings.EnterAction = CaptureAction.QuickSave;
            settings.EnterExit = true;
            settings.QuickSaveDirectory = settings.SaveDirectory;
            Key(Keys.Enter);
            Check(!form.IsDisposed && !Field<bool>("_finished"), "failed primary save keeps the editor open");
            settings.QuickSaveDirectory = folder.FullName;
            Key(Keys.Enter);
            Check(folder.GetFiles("*.png").Length == 2 && Field<bool>("_finished"), "successful retry completes editing");
            Check(history.Entries.Count == 2, "failed attempts do not duplicate history");
        }
        finally
        {
            Toast.Configure(notifications);
            folder.Delete(recursive: true);
        }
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
        Check(buttons[Array.FindIndex(AnnotationBar.BuiltInButtons, item => item.Id == "undo")].State.HasFlag(AccessibleStates.Unavailable), "undo is disabled before any annotation");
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
        Check(((AnnotationBar)typeof(CaptureForm).GetField("_bar", flags)!.GetValue(form)!).MarkingText,
            "H opens the marker in text mode");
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
        form.Focus();
        Check(Key(Keys.Control | Keys.A) && panel.Visible && shapes is [MarkerShape],
            "select all keeps translation open and retains annotations");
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
        ScrolledPageSwitch();
        PreferencesMotionLayout();
        using var form = new PreferencesForm(new AppSettings { DisplayLanguage = "en-US" });
        form.Show();
        Application.DoEvents();

        var categories = form.Controls.OfType<FluentSettingsLayout.NavigationButton>().OrderBy(category => category.TabIndex).ToArray();
        var labels = new[] { "常规", "界面", "截屏", "截屏历史", "贴图", "输出", "控制", "插件", "更新", "关于" };
        Check(categories.Length == labels.Length, "all ten preferences categories expose focusable controls");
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
        Check(categories[7].Checked && categories.Count(category => category.Checked) == 1,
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

    private static void LoadPreferences(PreferencesForm form)
    {
        _ = form.Handle;
        typeof(PreferencesForm).GetMethod("OnLoad", CaptureMembers)!.Invoke(form, [EventArgs.Empty]);
    }

    private static void PreferencesScreenshots(string directory)
    {
        Directory.CreateDirectory(directory);
        using var theme = AppTheme.Override(false);
        foreach (var language in SnipLite.Localization.LanguageService.Languages)
        {
            using var form = new PreferencesForm(new AppSettings { DisplayLanguage = language.Code })
            {
                FormBorderStyle = FormBorderStyle.None
            };
            LoadPreferences(form);
            foreach (var control in Descendants(form)) _ = control.Handle;
            form.PerformLayout();
            var navigation = form.Controls.OfType<FluentSettingsLayout.NavigationButton>().ToArray();
            Check(navigation.Length == 10 && navigation.Any(button => button.Text == UiText.T("插件")) &&
                navigation.All(button => form.ClientRectangle.Contains(button.Bounds)), "navigation: " + language.Code);
            Check(Descendants(form).Any(control => control.Text == language.NativeName), "selected language: " + language.Code);
            using var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            form.DrawToBitmap(image, form.ClientRectangle);
            image.Save(Path.Combine(directory, $"sniplite-preferences-{language.Code}.png"), ImageFormat.Png);
        }
    }

    private static void MouseSettings()
    {
        var previous = SnipLite.Localization.LanguageService.CurrentLanguage;
        try
        {
            foreach (var language in SnipLite.Localization.LanguageService.Languages)
                MouseSettings(language.Code);
        }
        finally { SnipLite.Localization.LanguageService.Configure(previous); }
    }

    private static void MouseSettings(string language)
    {
        var settings = new AppSettings { DisplayLanguage = language, PinOpacityModifiers = Keys.None, PinZoomModifiers = Keys.None };
        settings.PinResetMouse = settings.PinThumbnailMouse = settings.PinCloseMouse;
        using var form = new PreferencesForm(settings);
        LoadPreferences(form);
        form.SelectSubPage(PreferencesForm.ControlTab, 1);
        FluentButton ClickAction() => Descendants(form).OfType<FluentButton>()
            .Single(b => b.Name == nameof(settings.TrayClickAction));
        Check(ClickAction().DropDown && ClickAction().Text == UiText.T("截屏"), "tray click defaults to capture: " + language);
        FluentButton DoubleAction() => Descendants(form).OfType<FluentButton>()
            .Single(b => b.Name == nameof(settings.TrayDoubleClickAction));
        Check(DoubleAction().DropDown && DoubleAction().Text == UiText.T("无"), "tray double click is opt-in: " + language);
        Label[] Warnings() => Descendants(form).OfType<Label>()
            .Where(label => label.AccessibleRole == AccessibleRole.Alert && label.Text.Length > 0).ToArray();
        var warnings = Warnings();
        Check(warnings.Length == 3 && warnings[0].Text == UiText.T("缩放与透明度的按键重复，缩放优先。"),
            "previously saved conflicts appear directly on the mouse page");
        Check(warnings.Skip(1).All(label => label.Text.Contains(UiText.T("关闭贴图"))),
            "every shadowed gesture identifies the first matching action");
        form.Size = form.MinimumSize;
        Check(warnings.All(label => label.Parent!.ClientRectangle.Contains(label.Bounds) &&
            label.Parent.Controls.OfType<Button>().All(button => !button.Bounds.IntersectsWith(label.Bounds))),
            "warnings fit beside or below their controls: " + language);
        Check(warnings.All(label => label.AccessibleName == label.Text), "screen readers get conflict details: " + language);
        using (AppTheme.Override(true))
            Check(warnings.All(label => label.ForeColor == AppTheme.Current.ErrorText), "conflict text follows the theme");
        settings.PinZoomModifiers = Keys.Shift;
        settings.TrayClickAction = "translate";
        settings.TrayDoubleClickAction = "history";
        settings.PinResetMouse = settings.PinThumbnailMouse = new MouseBinding(Keys.None, PointerGesture.None);
        form.SelectSubPage(PreferencesForm.ControlTab, 1);
        Check(ClickAction().Text == UiText.T("截图翻译"), "tray click restores a localized command: " + language);
        Check(DoubleAction().Text == UiText.T("截屏历史"), "independent double-click action: " + language);
        settings.TrayClickAction = "missing/plugin";
        form.SelectSubPage(PreferencesForm.ControlTab, 1);
        Check(ClickAction().Text == UiText.T("操作不可用"), "tray click reports unavailable plugin: " + language);
        Check(Warnings().Length == 0, "distinct modifiers and disabled gestures do not conflict");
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
            form.SelectSubPage(1, 1);
            Check(Descendants(form).OfType<FluentToggle>().Count() == AnnotationBar.BuiltInButtons.Length + manager.Commands.Count, "individual built-in and enabled plugin toolbar switches");
            foreach (var tab in new[] { 1, PreferencesForm.PluginsTab })
            {
                form.SelectSubPage(tab, tab == 1 ? 1 : 0);
                var controls = Descendants(form).ToArray(); var scale = form.DeviceDpi / 96f;
                foreach (var size in new[] { new Size((int)(760 * scale), (int)(520 * scale)), new Size((int)(1160 * scale), (int)(800 * scale)) })
                {
                    form.ClientSize = size; Application.DoEvents();
                    Check(controls.SequenceEqual(Descendants(form)), "new preference pages retain controls during resize");
                    var tabs = form.Controls.OfType<FluentSettingsLayout.NavigationButton>().ToArray();
                    Check(tabs.Length == 10 && tabs.All(t => t.Bottom < form.ClientSize.Height - (int)(34 * scale)), "all ten navigation tabs fit");
                    Check(!tabs.Any(a => tabs.Any(b => a != b && a.Bounds.IntersectsWith(b.Bounds))), "plugin navigation does not overlap");
                    var scroller = form.Controls.OfType<Panel>().Single(panel => panel.AutoScroll);
                    Check(!scroller.HorizontalScroll.Visible, $"the preferences page reflows without horizontal scrolling ({tab}, {language.Code}, {scroller.ClientSize}, {scroller.DisplayRectangle}; {string.Join(", ", scroller.Controls.Cast<Control>().OrderByDescending(control => control.Right).Take(3).Select(control => $"{control.GetType().Name} {control.Bounds} {control.Text}"))})");
                    if (tab == 1 && language.Code == "zh-CN")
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
                    if (tab == 1)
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

    private static void BundledScrollSmoke(bool testHotkey = false)
    {
        var directory = Path.Combine(Path.GetTempPath(), "SnipLite-BundledSmoke-" + Guid.NewGuid().ToString("N"));
        using var target = new ScrollDemo { TopMost = true };
        var area = Screen.PrimaryScreen!.WorkingArea;
        void PlaceTarget(Form form) => form.Location = new Point(Math.Max(area.Left, area.Right - form.Width - 16), area.Top + 16);
        PlaceTarget(target);
        // Wait for the real window to become the hit target before sending any input.
        static async Task<WindowScrollTarget> WaitForTarget(Form expected, Rectangle region)
        {
            var deadline = Environment.TickCount64 + 2500;
            WindowScrollTarget scroll;
            do
            {
                await Task.Delay(50);
                scroll = new WindowScrollTarget(region);
                if (scroll.Window == expected.Handle && scroll.IsAvailable()) return scroll;
            } while (Environment.TickCount64 < deadline);
            throw new TimeoutException($"Expected window 0x{expected.Handle:X} at capture point, got {scroll.Description}.");
        }
        var host = new PluginHostServices(new AppSettings(), (_, _) => { });
        using var manager = new PluginManager(host, () => true,
            Path.Combine(directory, "plugins.json"), Path.Combine(directory, "plugins"));
        manager.DiscoverBundled(Path.Combine(directory, "bundled"));
        var command = manager.Commands.Single(command => command.Id == BundledScrollPlugin.CaptureCommand);
        Check(manager.Records.Single().Available && manager.Records.Single().Bundled, "the host exposes its embedded scrolling plugin");

        Exception? failure = null;
        var finished = false;
        var rounds = 0;
        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var timer = new System.Windows.Forms.Timer { Interval = 50 };
        var deadline = new System.Diagnostics.Stopwatch();
        timer.Tick += (_, _) =>
        {
            try
            {
                if (deadline.Elapsed > TimeSpan.FromSeconds(14))
                    throw new TimeoutException("Capture did not release the plugin after presenting the result.");
                if (Application.OpenForms.Cast<Form>().FirstOrDefault(form => form.GetType().Name == nameof(ScrollCaptureForm)) is { } capture
                    && capture.GetType().GetField("_finish", fields)?.GetValue(capture) is Button { Enabled: true } finish)
                {
                    Check(manager.BlocksScreenshots, "active collection blocks nested capture even with prior previews");
                    if (rounds == 1 && capture.GetType().GetField("_undo", fields)?.GetValue(capture) is not Button { Enabled: true })
                        return; // The second result must include stitched pixels from the first preview.
                    finished = true;
                    timer.Stop();
                    finish.PerformClick();
                }
            }
            catch (Exception error)
            {
                failure = error;
                timer.Stop();
                manager.Cancel();
                host.CloseResults();
            }
        };
        async Task Collect(Rectangle selection)
        {
            finished = false;
            deadline.Restart();
            timer.Start();
            await manager.ExecuteFromSelectionAsync(command.Id, selection, host);
            timer.Stop();
            Check(finished && !manager.IsRunning && !manager.BlocksScreenshots && manager.WhenIdle.IsCompleted,
                "completed capture releases plugin while result stays open");
            Check(Application.OpenForms.OfType<PluginImagePreview>().Count() == ++rounds, "each capture gets a separate window");
        }
        target.Shown += async (_, _) =>
        {
            try
            {
                target.BringToFront();
                target.Refresh();
                await Task.Delay(200);
                var initial = target.RectangleToScreen(new Rectangle(40, 64, 580, 560));
                Check((await WaitForTarget(target, initial)).Window == target.Handle, "initial capture sees the demo document");
                await Collect(initial);
                target.TopMost = false;
                var preview = Application.OpenForms.OfType<PluginImagePreview>().Single();
                Check(!preview.Modal && preview.Enabled && preview.Visible && target.Enabled, "preview does not disable any other window");
                PlaceTarget(preview);
                if (testHotkey) CheckPreviewHotkey(host, manager, preview);
                var view = preview.Controls.OfType<ZoomImageViewport>().Single();
                view.SetZoom(3);
                view.AutoScrollPosition = Point.Empty;
                await Task.Delay(150);
                var selection = view.RectangleToScreen(new Rectangle(40, 48, 500, 380));
                var scroll = await WaitForTarget(preview, selection);
                Check(scroll.Window == preview.Handle && scroll.SendWheel(1), "the first result can be targeted by the scroll plugin");
                await Task.Delay(100);
                Check(view.AutoScrollPosition.Y < 0, "native scroll input moves the preview");
                var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                void OpenCapture()
                {
                    var settings = new AppSettings { DetectWindows = false, DetectElements = false };
                    var overlay = new CaptureForm(SystemInformation.VirtualScreen, CaptureMode.Snip, settings, selection)
                    {
                        PluginButtons = manager.Commands.Select(c => (c.Id, c.Title.Get(host.Language), c.Icon)).ToArray()
                    };
                    overlay.PluginRequested += async (id, area) =>
                    {
                        try
                        {
                            Check(id == command.Id && area == selection, $"F1 forwards the selected preview region {area} vs {selection}");
                            await Collect(area);
                            second.SetResult();
                        }
                        catch (Exception ex) { second.SetException(ex); }
                    };
                    overlay.Shown += (_, _) => overlay.BeginInvoke(() =>
                        typeof(CaptureForm).GetMethod("Command", CaptureMembers)!.Invoke(overlay, [command.Id]));
                    host.ShowScreenshot(overlay);
                }
                host.ScreenshotRequested += OpenCapture;
                try { typeof(PluginImagePreview).GetMethod("ProcessCmdKey", CaptureMembers)!.Invoke(preview, [new Message(), Keys.F1]); }
                finally { host.ScreenshotRequested -= OpenCapture; }
                await second.Task.WaitAsync(TimeSpan.FromSeconds(18));
                var newer = Application.OpenForms.OfType<PluginImagePreview>().Single(f => f != preview);
                var stitched = (PluginImage)typeof(PluginImagePreview).GetField("_input", fields)!.GetValue(newer)!;
                Check(stitched.Image.Height > selection.Height, "recapture stitched multiple frames of the old preview");
                preview.Close();
                Check(newer.Visible && newer.Enabled && host.ShowingResult, "closing the original leaves the new preview usable");
                newer.Controls.OfType<ZoomImageViewport>().Single().Refresh();
                using (var borrowed = new PluginImage(new Bitmap(240, 160)))
                {
                    borrowed.Image.SetPixel(5, 10, Color.Blue);
                    await host.PreviewImageAsync(borrowed, default);
                    Check(borrowed.Image.GetPixel(5, 10).ToArgb() == Color.Blue.ToArgb(), "public preview keeps caller ownership");
                }
                var extra = Application.OpenForms.OfType<PluginImagePreview>().Single(f => f != newer);
                var snapshot = (PluginImage)typeof(PluginImagePreview).GetField("_input", fields)!.GetValue(extra)!;
                Check(snapshot.Image.GetPixel(5, 10).ToArgb() == Color.Blue.ToArgb(), "preview survives borrowed image disposal");
                extra.Close();
                try { _ = snapshot.Image.Width; Check(false, "preview should release its owned bitmap"); }
                catch (ArgumentException) { Check(true, "preview released owned bitmap"); }
            }
            catch (Exception error) { failure ??= error; }
            finally { host.CloseResults(); target.Close(); }
        };
        Application.Run(target);
        if (failure is not null) throw failure;
        Check(!host.ShowingResult && !manager.IsRunning, "all preview windows were released");
        if (testHotkey)
        {
            using var input = new PluginImage(new Bitmap(500, 300));
            using var viewer = host.CreatePreview(input, "SnipLite.png");
            viewer.Show();
            Application.DoEvents();
            CheckPreviewHotkey(host, manager, viewer);
        }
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
        var host = new FakeHost { CancelSelection = true };
        string extracted;
        using (var manager = new PluginManager(host, () => true, preferences))
        {
            manager.DiscoverBundled(cache);
            manager.Discover(imports);
            var bundled = manager.Records.Single();
            Check(bundled.Bundled && bundled.Available && !bundled.Loaded && bundled.Icon is not null,
                "clean profile exposes the command without loading the assembly");
            var command = manager.Commands.Single();
            Check(command.Id == BundledScrollPlugin.CaptureCommand, "legacy manual copy does not duplicate the command");
            const Keys binding = Keys.Control | Keys.Shift | Keys.F10;
            manager.SetHotkey(command.Id, binding);
            var bindings = new Dictionary<string, Keys>();
            manager.SetEnabled(bundled, false);
            manager.AddHotkeysTo(bindings);
            Check(bindings.Count == 0, "disabled plugin keeps its shortcut out of global bindings");
            manager.ExecuteAsync(command.Id).GetAwaiter().GetResult();
            Check(manager.Commands.Count == 0 && !Directory.Exists(cache), "disabled command stays dormant");
            manager.SetEnabled(bundled, true);
            manager.AddHotkeysTo(bindings);
            Check(bindings[command.Id] == binding, "reactivation restores the saved shortcut");
            Check(!bundled.Loaded && !Directory.Exists(cache), "enabling the bundle does not touch the disk cache");
            File.WriteAllText(cache, "block extraction");
            try { command.Execute(default).GetAwaiter().GetResult(); throw new Exception("expected extraction error"); }
            catch (IOException) { Check(!bundled.Loaded && manager.Commands.Single() == command, "failure keeps the command retryable"); }
            File.Delete(cache);
            manager.ExecuteAsync(command.Id).GetAwaiter().GetResult();
            var active = manager.Commands.Single();
            Check(bundled.Loaded && active.Title == command.Title && active.Id == command.Id && active.Icon == command.Icon,
                "activation preserves all command metadata");
            manager.ExecuteAsync(command.Id).GetAwaiter().GetResult();
            Check(host.Selections == 2 && manager.Commands.Single() == active && !manager.IsRunning,
                "second invocation reuses the active provider after cancellation");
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

    private static async Task VerifyCatalogPackage(string catalogPath, string packagePath, string? previousPackage)
    {
        var live = catalogPath == "live";
        var entries = live ? await PluginCatalog.FetchAsync(CancellationToken.None)
            : PluginCatalog.Parse(File.ReadAllBytes(catalogPath));
        var bytes = File.ReadAllBytes(packagePath);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
        var entry = entries.SingleOrDefault(item => hash.Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"No catalog entry matches the release SHA-256 {hash}.");
        var root = Directory.CreateTempSubdirectory("SnipLite-catalog-package-");
        try
        {
            var preferences = Path.Combine(root.FullName, "plugins.json");
            var packages = Path.Combine(root.FullName, "packages");
            // Exercise the downloaded package even when the same version ships with the host.
            File.WriteAllText(preferences, System.Text.Json.JsonSerializer.Serialize(
                new PluginPreferences { BundledScrollCaptureRemoved = true }));
            using var client = live ? null : new HttpClient(new PackageHandler(bytes));
            using (var manager = new PluginManager(new FakeHost(), () => true, preferences, packages))
            {
                if (previousPackage is not null)
                {
                    manager.ImportPackage(previousPackage);
                    var installed = manager.CatalogRecord(entry.Id)?.Manifest?.Version;
                    Check(installed is not null && PluginManager.CompareVersions(entry.Version, installed) > 0,
                        "the catalog offers a newer release of the installed plugin");
                    Console.WriteLine($"Upgrade {entry.Id} {installed} -> {entry.Version}");
                }
                await manager.InstallFromCatalogAsync(entry, CancellationToken.None, client);
                if (previousPackage is not null)
                    Check(manager.CatalogRecord(entry.Id)?.PendingVersion == entry.Version, "upgrade staged for restart");
            }
            using var restarted = new PluginManager(new FakeHost(), () => true, preferences, packages);
            restarted.DiscoverBundled(Path.Combine(root.FullName, "bundled"));
            restarted.DiscoverInstalled();
            var record = restarted.CatalogRecord(entry.Id);
            Check(record is { Bundled: false } && record.Manifest?.Version == entry.Version && record.Error.Length == 0,
                "the installed release still matches the catalog after restart");
            Console.WriteLine($"PASS: {entry.Id} {entry.Version} ({entry.Architecture}), host >= {entry.MinHostVersion}, {hash}");
        }
        finally { root.Delete(recursive: true); }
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
                Check(bundled.Bundled && bundled.Available, "the trial starts from the offline bundled plugin");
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
        Check(actual.Size == new Size(source.Width, height), $"image dimensions {actual.Size}, expected {source.Width} x {height}");
        for (var y = 0; y < height; y++)
        for (var x = 0; x < source.Width; x++)
            if (actual.GetPixel(x, y) != source.GetPixel(x, y)) throw new Exception($"Image differs at {x},{y}.");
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
            ImagePluginToolbars(plugins, preferences, temporary);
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
                await manager.ExecuteAsync("checks.fixture/export", snapshot: () => new(new Bitmap(177, 90)));
                Check(host.Messages.Contains("fixture-export:177"), "export uses supplied image without asking for a screen region");
                await manager.ExecuteAsync("checks.fixture/capture", snapshot: () => throw new InvalidOperationException());
                Check(host.Previews == 2, "a capture provider cannot be dispatched on a static image");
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
        public bool CancelSelection;
        public int Selections;
        public Action<Form>? OnStyleWindow;
        public Bitmap CaptureRegion(Rectangle bounds) => new(bounds.Width, bounds.Height);
        public Task<Rectangle?> SelectRegionAsync(CancellationToken token)
        {
            Selections++;
            return Task.FromResult<Rectangle?>(CancelSelection ? null : Selection);
        }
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
        _manager = new PluginManager(host, () => true, Path.Combine(AppContext.BaseDirectory, "demo-plugins.json"));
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
