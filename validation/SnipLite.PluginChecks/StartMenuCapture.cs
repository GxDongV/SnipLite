using SnipLite;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    // Opt-in interactive check. Use an unused key so a resident copy can keep F1.
    private static void StartMenuCapture()
    {
        static void Pump(int ms)
        {
            var deadline = Environment.TickCount64 + ms;
            do { Application.DoEvents(); Thread.Sleep(10); } while (Environment.TickCount64 < deadline);
        }

        using var owner = new Form { ShowInTaskbar = false, Width = 100, Height = 100 };
        void ToggleStart() => SendLanguageListMessage(owner.Handle, 0x0112, 0xF130, 0);
        var cursor = Cursor.Position;
        var settings = new AppSettings
        {
            AutoMagnifier = true, ShowCrosshair = true, CaptureCursor = false,
            CopyAfterCapture = false, DetectWindows = true, DetectElements = true, ExitCaptureOnDeactivate = true
        };
        var host = new PluginHostServices(settings, (_, _) => { });
        CaptureForm? shown = null;
        using var keys = new HotkeyHost();
        if (!keys.TryRegister(Keys.F13, "Start menu capture test", () =>
        {
            CoreLink.AllowSetForegroundWindow(Environment.ProcessId);
            shown = new CaptureForm(SystemInformation.VirtualScreen, CaptureMode.Snip, settings);
            host.ShowScreenshot(shown);
        }, out var error)) throw error;

        Check(StartMenuSnapshot.TryCreate(false, false) == null, "close Start before the test");
        void OpenCapture()
        {
            ToggleStart();
            Pump(650);
            Check(StartMenuSnapshot.TryCreate(false, false) != null, "Start must be open, not the separate Windows Search panel");
            keybd_event((byte)Keys.F13, 0, 0, 0);
            keybd_event((byte)Keys.F13, 0, 2, 0);
            Pump(1000);
        }
        try
        {
            owner.Show();
            Pump(200);
            OpenCapture();
            var capture = shown ?? throw new InvalidOperationException("Test hotkey not dispatched");
            T Field<T>(string name) => (T)typeof(CaptureForm).GetField(name, CaptureMembers)!.GetValue(capture)!;
            var menu = Field<StartMenuSnapshot>("_startMenu");
            Console.WriteLine($"Menu={menu?.Bounds}, elements={menu?.Elements.Length}, foreground={Win32.GetForegroundWindow() == capture.Handle}");
            Check(Win32.GetForegroundWindow() == capture.Handle && capture.ContainsFocus, "capture has foreground without a click");
            Check(menu != null && !menu.Bounds.IsEmpty && !menu.Bounds.Contains(Screen.FromRectangle(menu.Bounds).WorkingArea),
                "Start panel excludes the transparent desktop");
            Check(menu!.Elements.Length > 1, "Start controls survive launcher dismissal");
            var targets = Field<DesktopTargets>("_targets");
            var work = Screen.FromRectangle(menu.Bounds).WorkingArea;
            var outside = new[] { new Point(work.Left + 5, work.Top + 5), new Point(work.Right - 6, work.Top + 5) }
                .First(p => !menu.Bounds.Contains(p));
            Check(targets.NativeAt(outside, true).WindowBounds != menu.Bounds, "outside Start keeps desktop hit testing");
            var points = menu.Elements.Where(area => area.Width > 32 && area.Height > 32 && area.Width < menu.Bounds.Width / 3)
                .Select(area => new Point(area.Left + area.Width / 2, area.Top + area.Height / 2))
                .Distinct().Take(2).ToArray();
            Check(points.Length == 2, "two different control positions available");
            foreach (var point in points)
            {
                Cursor.Position = point;
                Pump(140);
                var local = capture.PointToClient(point);
                Check(WindowFromPoint(point) == capture.Handle, "Start cannot intercept the first selection");
                Check(capture.OwnedForms.Count(form => form.Visible) >= 2, "both crosshair lines are visible");
                var frame = Field<CaptureForm.MagnifierFrame>("_magnifierFrame");
                Check(frame.Sample == Field<Bitmap>("_screenshot").GetPixel(local.X, local.Y),
                    "color sample comes from the frozen desktop");
                Check(frame.Source.Contains(local) && WindowFromPoint(capture.PointToScreen(frame.Cell.Location)) == capture.Handle,
                    "magnifier follows the pointer above Start before the first mouse down");
                var current = Field<Rectangle>("_hoverTarget");
                Check(current.Contains(local) && current.Width < menu.Bounds.Width, "smart selection follows the control");
                var candidates = new HashSet<Rectangle>();
                var hit = targets.NativeAt(point, true, candidates);
                Check(hit.Window == 0 && hit.Bounds == capture.RectangleToScreen(current) && candidates.Contains(menu.Bounds),
                    "frozen control and parent are available for wheel selection");
                Check(targets.NativeAt(point, false).Bounds == menu.Bounds, "window-only hit ignores controls");
            }
            var at = capture.PointToClient(points[^1]);
            var original = Field<Rectangle>("_hoverTarget");
            void Wheel(int delta) => typeof(CaptureForm).GetMethod("OnMouseWheel", CaptureMembers)!
                .Invoke(capture, [new MouseEventArgs(MouseButtons.None, 0, at.X, at.Y, delta)]);
            Wheel(120);
            Check(Field<Rectangle>("_hoverTarget") != original, "wheel expands the Start target");
            Wheel(-120);
            Check(Field<Rectangle>("_hoverTarget") == original, "wheel restores the control");
            foreach (var method in new[] { "OnMouseDown", "OnMouseUp" })
                typeof(CaptureForm).GetMethod(method, CaptureMembers)!
                    .Invoke(capture, [new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0)]);
            Check(Field<Rectangle>("_selection") == original, "first click selects the frozen control");
            owner.Activate();
            Pump(150);
            Check(capture.IsDisposed, "ordinary deactivation still exits after Start handoff");

            settings.DetectWindows = settings.DetectElements = false;
            settings.ExitCaptureOnDeactivate = false;
            shown = null;
            OpenCapture();
            Check(shown is { Visible: true, ContainsFocus: true } && Win32.GetForegroundWindow() == shown.Handle,
                "manual selection receives focus without automation");
            Check(typeof(CaptureForm).GetField("_targets", CaptureMembers)!.GetValue(shown) == null,
                "manual capture does not create smart targets");
            var start = shown!.PointToClient(points[0]);
            Check(WindowFromPoint(points[0]) == shown.Handle, "manual capture owns the former Start location");
            foreach (var (method, offset) in new[] { ("OnMouseDown", 0), ("OnMouseMove", 100), ("OnMouseUp", 100) })
                typeof(CaptureForm).GetMethod(method, CaptureMembers)!.Invoke(shown,
                    [new MouseEventArgs(MouseButtons.Left, 1, start.X + offset, start.Y + offset, 0)]);
            Check((Rectangle)typeof(CaptureForm).GetField("_selection", CaptureMembers)!.GetValue(shown)!
                == new Rectangle(start, new Size(100, 100)), "manual selection preserves pixel coordinates");
            shown.Dispose();
            shown = null;
            Pump(150);
            settings.DetectWindows = true;
            OpenCapture();
            Check(shown is { Visible: true, ContainsFocus: true } && Win32.GetForegroundWindow() == shown.Handle,
                "window-only mode receives focus");
            var windowMenu = (StartMenuSnapshot)typeof(CaptureForm).GetField("_startMenu", CaptureMembers)!.GetValue(shown)!;
            Check(windowMenu.Bounds.Contains(points[0]) && !windowMenu.Bounds.Contains(work),
                "window-only mode targets the Start panel without the desktop");
            var panelPoint = shown!.PointToClient(points[0]);
            Cursor.Position = points[0];
            Pump(160);
            Check((Rectangle)typeof(CaptureForm).GetField("_hoverTarget", CaptureMembers)!.GetValue(shown)!
                == shown.RectangleToClient(windowMenu.Bounds), $"only the menu is selected at {panelPoint}");
        }
        finally
        {
            shown?.Dispose();
            Cursor.Position = cursor;
            if (StartMenuSnapshot.TryCreate(false, false) != null) ToggleStart();
        }
    }
}
