using System.Drawing.Imaging;
using System.Reflection;
using SnipLite;
using SnipLite.Plugins;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void CheckResidentCore()
    {
        var settings = new AppSettings { CaptureHotkey = Keys.F1, PinHotkey = Keys.F3,
            CopyCoordinatesHotkey = Keys.Control | Keys.C, HotkeysEnabled = true };
        var keys = HotkeyDefinitions.GlobalBindings(settings);
        Check(keys[nameof(AppSettings.CaptureHotkey)] == Keys.F1 &&
            keys[nameof(AppSettings.PinHotkey)] == Keys.F3, "global keys dispatch by setting name");
        Check(!keys.ContainsKey(nameof(AppSettings.CopyCoordinatesHotkey)), "capture-local key stays local");
        var reordered = keys.Reverse().ToDictionary();
        Check(HotkeyDefinitions.SameBindings(keys, reordered), "registration order does not change bindings");
        reordered[nameof(settings.PinHotkey)] = Keys.F9;
        Check(!HotkeyDefinitions.SameBindings(keys, reordered), "a changed binding needs registration");
        var distinct = new AppSettings();
        foreach (var (_, name, read) in HotkeyDefinitions.Items)
        {
            var property = typeof(AppSettings).GetProperty(name)!;
            property.SetValue(distinct, Keys.Shift | Keys.F24);
            Check(read(distinct) == (Keys.Shift | Keys.F24), $"shortcut reader matches {name}");
            property.SetValue(distinct, Keys.None);
        }
        settings.HotkeysEnabled = false;
        Check(HotkeyDefinitions.GlobalBindings(settings).Count == 0, "disable global keys in the core");

        using var image = new Bitmap(73, 32);
        image.SetPixel(19, 15, Color.Magenta);
        var png = CaptureHistory.Encode(image);
        var bounds = new Rectangle(-600, 301, 73, 32);
        var point = new Point(-350, 42);
        var time = DateTime.Now;
        SessionHistory holder;
        using (var writer = SessionHistory.Save(new([new(png, bounds, time)], [new(png, point)], 3, uint.MaxValue)))
            holder = SessionHistory.Open(writer.Name);
        using (holder)
        using (var reader = SessionHistory.Open(holder.Name))
        {
            var state = reader.Read();
            var capture = state.Captures.Single();
            var pin = state.Pins.Single();
            Check(capture.Time == time && capture.Bounds == bounds, "history preserves time and negative coordinates");
            Check(pin.Location == point && state.Group == 3 && state.Sequence == uint.MaxValue,
                "pin location, group and clipboard sequence survive a handoff");
            Check(ReferenceEquals(capture.Png, pin.Png), "two histories share the same PNG after waking");
            using var decoded = capture.Image();
            Check(decoded.GetPixel(19, 15).ToArgb() == Color.Magenta.ToArgb(), "decoded history pixels survive handoff");
            var restored = new CaptureHistory();
            restored.Restore(state.Captures, 0);
            Check(restored.Entries.Count == 0, "restoring history respects a reduced limit");
        }
        var original = string.Concat(Enumerable.Repeat("\t\"目录 📁\"\r\n  ", 512));
        using var mixed = SessionHistory.Save(new([], [new(png, point), new(png, point, original)], 1, null));
        var pins = mixed.Read().Pins;
        Check(pins[0].SourceText == null && pins[1].SourceText == original && ReferenceEquals(pins[0].Png, pins[1].Png),
            "source text follows its own pin across a worker handoff, even when PNG data is shared");
        using var empty = SessionHistory.Save(new([], [], 1, null));
        Check(empty.Read().Sequence is null, "no prior clipboard access differs from a zero sequence");
    }

    private static void CheckTrayStartup()
    {
        var previous = LanguageService.CurrentLanguage;
        using var plugins = new PluginManager(new FakeHost(), () => true,
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json"));
        var context = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(TrayContext));
        var trayType = typeof(TrayContext);
        var settings = new AppSettings { EnhancedTrayMenu = true, HotkeysEnabled = false };
        trayType.GetField("_settings", CaptureMembers)!.SetValue(context, settings);
        trayType.GetField("_plugins", CaptureMembers)!.SetValue(context, plugins);
        trayType.GetField("_history", CaptureMembers)!.SetValue(context, new CaptureHistory());
        var anchor = Cursor.Position;
        try
        {
            foreach (var language in LanguageService.Languages)
            {
                settings.DisplayLanguage = language.Code;
                LanguageService.Configure(language.Code);
                var tip = LanguageService.Format("SnipLite {0} | {1} 截图 | {2} 贴图", AppInfo.Version,
                    HotkeyDefinitions.Format(settings.CaptureHotkey), HotkeyDefinitions.Format(settings.PinHotkey));
                Check(TrayContext.TrayTip(settings) == tip[..Math.Min(tip.Length, 63)], "direct tray resource matches localized text");
                using var menu = (TrayMenu)trayType.GetMethod("BuildMenu", CaptureMembers)!.Invoke(context, null)!;
                Check(menu.Items.Count == 0, "unopened tray has no allocated command items");
                menu.ShowAt(anchor);
                int count = menu.Items.Count;
                Check(count >= 10 && menu.Visible && menu.Items[0].Text == UiText.T("截屏"),
                    "first tray opening populates the selected language");
                var toggle = menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == UiText.T("全局快捷键"));
                Check(!toggle.Checked, "disabled hotkey state on first opening");
                settings.HotkeysEnabled = true;
                menu.Close();
                menu.ShowAt(anchor);
                Check(toggle.Checked && count == menu.Items.Count, "reopening updates state without duplicates");
                settings.HotkeysEnabled = false;
            }
        }
        finally { LanguageService.Configure(previous); }
    }

    private static void CheckPluginCleanup()
    {
        using var plugins = new PluginManager(new FakeHost(), () => true,
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json"));
        plugins.Records.Add(new PluginRecord("mock")
        {
            Manifest = new PluginManifest { Id = "mock" }, Enabled = true, Loaded = true
        });
        var commands = (List<RegisteredPluginCommand>)typeof(PluginManager)
            .GetField("_commands", CaptureMembers)!.GetValue(plugins)!;
        int completed = 0;
        plugins.CommandFinished += () =>
        {
            Check(!plugins.IsRunning && plugins.WhenIdle.IsCompleted, "cleanup runs only after plugin becomes idle");
            completed++;
        };
        commands.Add(new("mock/normal", new("Test", "Test"), _ => Task.CompletedTask, null));
        commands.Add(new("mock/cancel", new("Test", "Test"), token =>
        {
            plugins.Cancel();
            return Task.FromCanceled(token);
        }, null));
        plugins.ExecuteAsync("mock/normal").GetAwaiter().GetResult();
        plugins.ExecuteAsync("mock/cancel").GetAwaiter().GetResult();
        plugins.ExecuteAsync("mock/missing").GetAwaiter().GetResult();
        Check(completed == 2, "each completed or canceled command schedules cleanup exactly once");
    }

    private static void CheckCompactAnnotations()
    {
        var crop = new Rectangle(47, 29, 1010, 670);
        using var screen = new Bitmap(1100, 720);
        List<Shape> shapes = [new RectShape
        {
            Rect = new Rectangle(635, 350, 70, 94), Width = 7, Color = Color.FromArgb(172, Color.Coral)
        }];
        var ellipse = new EllipseShape { Rect = new Rectangle(650, 398, 78, 44), Width = 12 };
        var compact = AnnotationGeometry.LayerBounds(crop, shapes, ellipse);
        Check(compact.Width == 256 && compact.Height == 256, "small annotations use one tile");
        Compare(ellipse);
        shapes.Add(ellipse);
        Compare(null);
        Compare(new RectShape { Rect = new Rectangle(crop.Right - 9, crop.Bottom - 12, 100, 60), Width = 25 });
        Compare(new EllipseShape { Rect = new Rectangle(crop.X - 40, crop.Y - 15, 115, 100), Fill = true });
        Check(AnnotationGeometry.LayerBounds(crop, shapes, new ArrowShape()) == crop,
            "unbounded tools retain the full drawing layer");

        void Compare(Shape? current)
        {
            var area = AnnotationGeometry.LayerBounds(crop, shapes, current);
            using var original = new Bitmap(crop.Width, crop.Height, PixelFormat.Format32bppPArgb);
            using var reduced = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
            AnnotationRenderer.RenderLayer(original, crop, screen, shapes, current);
            AnnotationRenderer.RenderLayer(reduced, area, screen, shapes, current);
            for (int y = 0; y < crop.Height; y++)
            for (int x = 0; x < crop.Width; x++)
            {
                var px = x + crop.Left;
                var py = y + crop.Top;
                var value = area.Contains(px, py) ? reduced.GetPixel(px - area.Left, py - area.Top).ToArgb() : 0;
                if (value != original.GetPixel(x, y).ToArgb())
                    throw new InvalidOperationException($"annotation pixel differs at {px}, {py}");
            }
            Check(true, "compact layer matches full annotation pixels including translucent edges");
        }
    }

    private static void OcrModelChecks(string package)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var folder = Path.Combine(root.FullName, "models");
            var store = new EnhancedOcrModel(folder);
            var path = Path.Combine(root.FullName, "settings.json");
            File.WriteAllText(path, """{"OcrEngine":0}""");
            var settings = AppSettings.LoadFrom(path);
            Check(settings.OcrModel == OcrModelKind.Tiny && !store.Installed, "default and old preferences are offline");
            settings.OcrModel = OcrModelKind.Small;
            settings.SaveTo(path);
            Check(AppSettings.LoadFrom(path).OcrModel == OcrModelKind.Small, "persist Small");
            using var strip = new Bitmap(480, 38);
            using (var g = Graphics.FromImage(strip))
            using (var font = new Font("Microsoft YaHei UI", 20, GraphicsUnit.Pixel))
            {
                g.Clear(Color.White);
                g.DrawString("SnipLite 12345 Windows 11", font, Brushes.Black, 10, 4);
            }
            void Read(OcrModelKind requested, OcrModelKind expected)
            {
                var doc = SimdOcr.RecognizeAsync(strip, requested, store, CancellationToken.None).GetAwaiter().GetResult();
                var model = typeof(SimdOcr).GetField("_loadedModel", BindingFlags.NonPublic | BindingFlags.Static)!;
                Check((OcrModelKind)model.GetValue(null)! == expected, "selected " + expected);
                Check(doc.Text.Contains("12345"), "recognize padded strip " + doc.Text);
                Check(doc.Characters.All(c => c.Bounds.Y >= 0 && c.Bounds.Bottom <= strip.Height && c.Bounds.Height > 0)
                    && doc.Characters.Any(c => c.Bounds.Top <= 19 && c.Bounds.Bottom >= 19), "strip coordinates");
            }
            Read(OcrModelKind.Small, OcrModelKind.Tiny);
            using var incomplete = new MemoryStream([1,2,3]);
            try { store.InstallAsync(incomplete, null, default).GetAwaiter().GetResult(); Check(false, "bad package accepted"); }
            catch (InvalidDataException) { Check(!store.Installed, "incomplete package rejected"); }
            try { store.InstallAsync(incomplete, null, new CancellationToken(true)).GetAwaiter().GetResult(); Check(false, "canceled import"); }
            catch (OperationCanceledException) { Check(!Directory.EnumerateFileSystemEntries(folder).Any(), "cancel cleans stage"); }
            if (package == "download")
                store.DownloadAsync(new Progress<int>(), default).GetAwaiter().GetResult();
            else
            {
                using var input = File.OpenRead(package);
                store.InstallAsync(input, null, default).GetAwaiter().GetResult();
            }
            Check(store.Installed && Directory.GetFiles(folder).Length == 3, "only model data installed");
            Read(OcrModelKind.Small, OcrModelKind.Small);
            Read(OcrModelKind.Tiny, OcrModelKind.Tiny);
            using (var file = File.OpenWrite(Path.Combine(folder, "dict.txt"))) file.WriteByte(0xff);
            Read(OcrModelKind.Small, OcrModelKind.Tiny);
            Check(!store.Installed, "damaged model can be installed again");
        }
        finally { SimdOcr.TryReleaseIdle(0); root.Delete(true); }
    }

    private static void MemoryLifetime()
    {
        CheckCompactAnnotations();
        CheckPluginCleanup();
        CheckTrayStartup();
        CheckResidentCore();
        using var source = new Bitmap(640, 160, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(source))
        using (var font = new Font("Arial", 28))
        {
            graphics.Clear(Color.White);
            graphics.DrawString("SnipLite 12345", font, Brushes.Black, 10, 10);
        }

        var document = SimdOcr.RecognizeAsync(source, OcrModelKind.Tiny).GetAwaiter().GetResult();
        Check(document.Text.Contains("12345"), "real OCR recognizes synthetic input");
        bool Release(int delay) => SimdOcr.TryReleaseIdle(delay);
        Check(!Release(60_000), "a stale timer cannot unload a recently used model");
        var gate = (SemaphoreSlim)typeof(SimdOcr).GetField("Gate", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        gate.Wait();
        try { Check(!Release(0), "inference owns the model until it finishes"); }
        finally { gate.Release(); }
        Check(Release(0) && !Release(0), "idle engine released exactly once");
        try
        {
            SimdOcr.RecognizeAsync(source, OcrModelKind.Tiny, new CancellationToken(true)).GetAwaiter().GetResult();
            Check(false, "canceled OCR must not start");
        }
        catch (OperationCanceledException) { Check(!Release(0), "canceled request leaves the model unloaded"); }
        var reloaded = SimdOcr.RecognizeAsync(source, OcrModelKind.Tiny).GetAwaiter().GetResult();
        Check(document.Text == reloaded.Text && document.Characters.SequenceEqual(reloaded.Characters),
            "reloading preserves text and geometry");
        using var alpha = new Bitmap(source.Width, source.Height);
        using (var g = Graphics.FromImage(alpha))
        using (var font = new Font("Arial", 28))
            g.DrawString("SnipLite 12345", font, Brushes.Black, 10, 10);
        Check(SimdOcr.RecognizeAsync(alpha, OcrModelKind.Tiny).GetAwaiter().GetResult().Text == document.Text,
            "transparent OCR input still renders against white");
        Check(alpha.GetPixel(0, 0).A == 0, "recognition leaves input unchanged");
        Release(0);

        using var rgb = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(rgb)) g.DrawImageUnscaled(source, Point.Empty);
        Check(SimdOcr.RecognizeAsync(rgb, OcrModelKind.Tiny).GetAwaiter().GetResult().Text == document.Text,
            "RGB snapshots use the same channels as ARGB");
        Release(0);

        var expired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Released() => expired.TrySetResult();
        SimdOcr.EngineReleased += Released;
        try
        {
            var first = SimdOcr.RecognizeAsync(source, OcrModelKind.Tiny).GetAwaiter().GetResult();
            var second = SimdOcr.RecognizeAsync(source, OcrModelKind.Tiny).GetAwaiter().GetResult();
            Check(!expired.Task.IsCompleted, "back-to-back recognition reuses the model");
            Check(expired.Task.Wait(2000), "short idle period automatically unloads the model");
            Check(!Release(0) && first.Text == second.Text, "selection remains available after expiry");
        }
        finally { SimdOcr.EngineReleased -= Released; }

        var history = new CaptureHistory();
        var region = new Rectangle(-100, 30, source.Width, source.Height);
        var settings = new AppSettings { PinAutoOcr = false, HistoryImageLimit = 2 };
        using (var pin = new PinForm((Bitmap)source.Clone(), settings: settings))
        {
            typeof(PinForm).GetMethod("RecordHistory", CaptureMembers)!.Invoke(pin, null);
            history.Add(pin.Image, region, 2, pin.HistoryPng!);
            Check(ReferenceEquals(pin.HistoryPng, history.Entries.Single().Png),
                "capture and pin history share one encoding");
        }
        Check(PinForm.RecoverableCount == 1, "closed pin is recoverable");
        PinForm.TrimHistory(0);
        using (var restored = history.Entries.Single().Image())
            Check(restored.Size == source.Size && restored.GetPixel(0, 0).ToArgb() == Color.White.ToArgb(),
                "clearing pin history keeps the capture usable");
        history.Add(source, region, 0);
        Check(history.Entries.Count == 0, "zero limit clears capture history");

        // Exercise the exact GDI screen path with synthetic pixels and a non-zero crop.
        var native = source.GetHbitmap();
        var dc = CreateCompatibleDC(0);
        var previous = SelectObject(dc, native);
        try
        {
            using var frozen = ScreenCapture.CaptureFromDc(dc, new Rectangle(Point.Empty, source.Size));
            var form = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(CaptureForm));
            typeof(CaptureForm).GetField("_screenshot", CaptureMembers)!.SetValue(form, frozen);
            typeof(CaptureForm).GetField("_shapes", CaptureMembers)!.SetValue(form, new List<Shape>());
            var crop = new Rectangle(3, 2, 520, 100);
            using var result = (Bitmap)typeof(CaptureForm).GetMethod("RenderComposite", CaptureMembers)!
                .Invoke(form, [crop])!;
            Check(result.Size == crop.Size, "plain composite retains exact crop dimensions");
            var matches = true;
            for (var y = 0; y < crop.Height; y++)
                for (var x = 0; x < crop.Width; x++)
                    matches &= result.GetPixel(x, y).ToArgb() == source.GetPixel(x + crop.X, y + crop.Y).ToArgb();
            Check(matches, "plain composite preserves every channel, including opacity");
            result.SetPixel(0, 0, Color.Magenta);
            Check(frozen.GetPixel(crop.X, crop.Y).ToArgb() == Color.White.ToArgb(),
                "editing output does not modify the frozen source");
        }
        finally
        {
            SelectObject(dc, previous);
            DeleteDC(dc);
            DeleteObject(native);
        }
    }
}
