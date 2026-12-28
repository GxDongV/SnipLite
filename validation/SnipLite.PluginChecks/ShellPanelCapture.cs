using SnipLite;
using SnipLite.Plugins;
using UIA = Interop.UIAutomationClient;

namespace SnipLiteChecks;

internal static partial class Program
{
    private enum ShellPanelKind { Start, QuickSettings, Notifications, Search, TrayOverflow }

    private static void ShellPanelGeometry()
    {
        var host = new Rectangle(-576, -120, 576, 2088);
        var wrapper = new Rectangle(-576, -120, 384, 1392);
        var bottom = new Rectangle(-558, 1446, 540, 504);
        var child = new Rectangle(-524, 1500, 144, 72);
        var top = new Rectangle(-558, -102, 540, 1300);
        Check(ShellPanelSnapshot.VisiblePanels(host, [child, bottom, wrapper]).SequenceEqual([bottom]),
            "transparent wrapper on a negative-coordinate display is ignored");
        var separate = ShellPanelSnapshot.VisiblePanels(host, [child, bottom, top]);
        Check(separate.Length == 2 && separate.Contains(top) && separate.Contains(bottom) &&
            separate.All(p => !p.Contains(-330, 1350)), "separate flyouts preserve the gap between them");
        Check(ShellPanelSnapshot.VisiblePanels(host, [child, wrapper]).Length == 0,
            "incomplete geometry does not select the entire screen edge");
        using var ordinary = new Form { FormBorderStyle = FormBorderStyle.None, TopMost = true, ShowInTaskbar = false };
        ordinary.Show();
        ordinary.Activate();
        Application.DoEvents();
        Check(ShellPanelSnapshot.TryCreate(true, true) == null, "ordinary borderless topmost windows use normal selection");
    }
    // Opt-in interactive check. Use an unused key so a resident copy can keep F1.
    private static void ShellPanelCapture(ShellPanelKind kind, Keys key = Keys.None)
    {
        static void Pump(int ms)
        {
            var deadline = Environment.TickCount64 + ms;
            do { Application.DoEvents(); Thread.Sleep(10); } while (Environment.TickCount64 < deadline);
        }

        using var owner = new Form { ShowInTaskbar = false, Width = 100, Height = 100 };
        void Toggle(bool taskbarClick)
        {
            if (taskbarClick)
            {
                var automation = (UIA.IUIAutomation)new UIA.CUIAutomation8();
                var shell = FindWindow("Shell_TrayWnd", null);
                var taskbar = automation.ElementFromHandle(shell);
                var items = taskbar.FindAll(UIA.TreeScope.TreeScope_Descendants,
                    automation.CreatePropertyCondition(30011, "SystemTrayIcon"));
                var expand = Enumerable.Range(0, items.Length).Select(items.GetElement)
                    .Single(item => item.CurrentIsOffscreen == 0 && (kind == ShellPanelKind.TrayOverflow
                        ? item.CurrentClassName == "SystemTray.NormalButton" && item.CurrentName is "显示隐藏的图标" or "Show hidden icons"
                        : item.CurrentClassName == "SystemTray.OmniButtonRight"
                            && (item.CurrentName.StartsWith("音量") || item.CurrentName.StartsWith("Volume"))));
                var edges = expand.CurrentBoundingRectangle;
                var point = new Point((edges.left + edges.right) / 2, (edges.top + edges.bottom) / 2);
                Cursor.Position = point;
                Pump(80);
                Check(Cursor.Position == point && GetAncestor(WindowFromPoint(point), 2) == shell
                    && automation.ElementFromPoint(new UIA.tagPOINT { x = point.X, y = point.Y }).CurrentName == expand.CurrentName,
                    "only click the verified taskbar button");
                mouse_event(2, 0, 0, 0, 0);
                mouse_event(4, 0, 0, 0, 0);
                return;
            }
            if (kind == ShellPanelKind.Start)
            {
                SendLanguageListMessage(owner.Handle, 0x0112, 0xF130, 0);
                return;
            }
            keybd_event((byte)Keys.LWin, 0, 0, 0);
            keybd_event((byte)key, 0, 0, 0);
            keybd_event((byte)key, 0, 2, 0);
            keybd_event((byte)Keys.LWin, 0, 2, 0);
        }
        var cursor = Cursor.Position;
        var settings = new AppSettings
        {
            AutoMagnifier = true, ShowCrosshair = true, CaptureCursor = false,
            CopyAfterCapture = false, DetectWindows = true, DetectElements = true, ExitCaptureOnDeactivate = true
        };
        var host = new PluginHostServices(settings, (_, _) => { });
        CaptureForm? shown = null;
        ShellPanelSnapshot? active = null;
        using var keys = new HotkeyHost();
        if (!keys.TryRegister(Keys.F13, "Shell panel capture test", () =>
        {
            CoreLink.AllowSetForegroundWindow(Environment.ProcessId);
            shown = new CaptureForm(SystemInformation.VirtualScreen, CaptureMode.Snip, settings);
            host.ShowScreenshot(shown);
        }, out var error)) throw error;

        Check(ShellPanelSnapshot.TryCreate(false, false) == null, "close shell panels before the test");
        bool TrayVisible() => IsWindowVisible(FindWindow("TopLevelWindowForOverflowXamlIsland", null));
        void OpenCapture(bool taskbarClick = false)
        {
            if (kind == ShellPanelKind.TrayOverflow)
            {
                // Unlike Win+A, the overflow can stay open behind a capture.
                if (TrayVisible())
                {
                    Toggle(true);
                    Pump(400);
                    Check(!TrayVisible(), "previous tray fixture dismissed");
                }
                taskbarClick = true;
            }
            Toggle(taskbarClick);
            Pump(650);
            active = ShellPanelSnapshot.TryCreate(false, false);
            Check(active != null, $"expected foreground panel: {kind}");
            keybd_event((byte)Keys.F13, 0, 0, 0);
            keybd_event((byte)Keys.F13, 0, 2, 0);
            Pump(1000);
        }
        try
        {
            owner.Show();
            Pump(200);
            OpenCapture(taskbarClick: kind == ShellPanelKind.QuickSettings);
            var capture = shown ?? throw new InvalidOperationException("Test hotkey not dispatched");
            T Field<T>(string name) => (T)typeof(CaptureForm).GetField(name, CaptureMembers)!.GetValue(capture)!;
            var menu = Field<ShellPanelSnapshot>("_shellPanel");
            var bounds = menu.Panels.OrderByDescending(p => p.Bottom).FirstOrDefault();
            Console.WriteLine($"{kind}: {string.Join(" ", menu.Panels)}, elements={menu.Elements.Length}, foreground={Win32.GetForegroundWindow() == capture.Handle}");
            Check(Win32.GetForegroundWindow() == capture.Handle && capture.ContainsFocus, "capture has foreground without a click");
            Check(!bounds.IsEmpty && !bounds.Contains(Screen.FromRectangle(bounds).WorkingArea),
                "panel excludes the transparent desktop");
            Check(menu.Elements.Length > 1, "Panel controls survive dismissal");
            var targets = Field<DesktopTargets>("_targets");
            Check(!menu.StillForeground && !menu.CanDismiss, "the old foreground panel cannot be dismissed twice");
            var work = Screen.FromRectangle(bounds).WorkingArea;
            var outside = new[] { new Point(work.Left + 5, work.Top + 5), new Point(work.Right - 6, work.Top + 5) }
                .First(p => !bounds.Contains(p));
            Check(targets.NativeAt(outside, true).WindowBounds != bounds, "outside panel keeps desktop hit testing");
            foreach (var panel in menu.Panels)
            {
                var middle = new Point(panel.Left + panel.Width / 2, panel.Top + panel.Height / 2);
                Check(targets.NativeAt(middle, false).Bounds == panel && WindowFromPoint(middle) == capture.Handle,
                    "each independent surface is selectable and no longer intercepts clicks");
            }
            var points = menu.Elements.Where(area => bounds.Contains(area) && area.Width > 16 && area.Height > 16 && area.Width < bounds.Width)
                .Select(area => new Point(area.Left + area.Width / 2, area.Top + area.Height / 2))
                .Distinct().Take(2).ToArray();
            Check(points.Length == 2, "two different control positions available");
            foreach (var point in points)
            {
                Cursor.Position = point;
                Pump(140);
                var local = capture.PointToClient(point);
                Check(WindowFromPoint(point) == capture.Handle, "Panel cannot intercept the first selection");
                Check(capture.OwnedForms.Count(form => form.Visible) >= 2, "both crosshair lines are visible");
                var frame = Field<CaptureForm.MagnifierFrame>("_magnifierFrame");
                Check(frame.Sample == Field<Bitmap>("_screenshot").GetPixel(local.X, local.Y),
                    "color sample comes from the frozen desktop");
                Check(frame.Source.Contains(local) && WindowFromPoint(capture.PointToScreen(frame.Cell.Location)) == capture.Handle,
                    "magnifier follows the pointer above panel before the first mouse down");
                Check(frame.Info.Length > 0 && WindowFromPoint(capture.PointToScreen(frame.Label.Location)) == capture.Handle,
                    "coordinates and color label are above the live shell");
                var current = Field<Rectangle>("_hoverTarget");
                Check(current.Contains(local) && current.Width < bounds.Width, "smart selection follows the control");
                var candidates = new HashSet<Rectangle>();
                var hit = targets.NativeAt(point, true, candidates);
                Check(hit.Window == 0 && hit.Bounds == capture.RectangleToScreen(current) && candidates.Contains(bounds),
                    "frozen control and parent are available for wheel selection");
                Check(targets.NativeAt(point, false).Bounds == bounds, "window-only hit ignores controls");
            }
            var at = capture.PointToClient(points[^1]);
            var original = Field<Rectangle>("_hoverTarget");
            void Wheel(int delta) => typeof(CaptureForm).GetMethod("OnMouseWheel", CaptureMembers)!
                .Invoke(capture, [new MouseEventArgs(MouseButtons.None, 0, at.X, at.Y, delta)]);
            Wheel(120);
            Check(Field<Rectangle>("_hoverTarget") != original, "wheel expands the panel target");
            Wheel(-120);
            Check(Field<Rectangle>("_hoverTarget") == original, "wheel restores the control");
            foreach (var method in new[] { "OnMouseDown", "OnMouseUp" })
                typeof(CaptureForm).GetMethod(method, CaptureMembers)!
                    .Invoke(capture, [new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0)]);
            Check(Field<Rectangle>("_selection") == original, "first click selects the frozen control");
            owner.Activate();
            Pump(150);
            Check(capture.IsDisposed, "ordinary deactivation still exits after panel handoff");

            settings.DetectWindows = settings.DetectElements = false;
            settings.ExitCaptureOnDeactivate = false;
            shown = null;
            OpenCapture();
            Check(shown is { Visible: true, ContainsFocus: true } && Win32.GetForegroundWindow() == shown.Handle,
                "manual selection receives focus without automation");
            Check(typeof(CaptureForm).GetField("_targets", CaptureMembers)!.GetValue(shown) == null,
                "manual capture does not create smart targets");
            var origin = new Point(bounds.Left + bounds.Width / 2 - 50, bounds.Top + bounds.Height / 2 - 50);
            var start = shown!.PointToClient(origin);
            Check(WindowFromPoint(origin) == shown.Handle, "manual capture owns the former panel location");
            foreach (var (method, offset) in new[] { ("OnMouseDown", 0), ("OnMouseMove", 100), ("OnMouseUp", 100) })
                typeof(CaptureForm).GetMethod(method, CaptureMembers)!.Invoke(shown,
                    [new MouseEventArgs(MouseButtons.Left, 1, start.X + offset, start.Y + offset, 0)]);
            var manual = (Rectangle)typeof(CaptureForm).GetField("_selection", CaptureMembers)!.GetValue(shown)!;
            Check(manual == new Rectangle(start, new Size(100, 100)), $"manual selection at {start} returned {manual}");
            shown.Dispose();
            shown = null;
            Pump(150);
            settings.DetectWindows = true;
            owner.Hide();
            Pump(180);
            OpenCapture();
            Check(shown is { Visible: true, ContainsFocus: true } && Win32.GetForegroundWindow() == shown.Handle,
                "window-only mode receives focus");
            var windowMenu = (ShellPanelSnapshot)typeof(CaptureForm).GetField("_shellPanel", CaptureMembers)!.GetValue(shown)!;
            var windowBounds = windowMenu.PanelAt(points[0]) ?? Rectangle.Empty;
            Check(windowBounds.Contains(points[0]) && !windowBounds.Contains(work),
                "window-only mode targets the panel without the desktop");
            var panelPoint = shown!.PointToClient(points[0]);
            Cursor.Position = points[0];
            Pump(160);
            Check((Rectangle)typeof(CaptureForm).GetField("_hoverTarget", CaptureMembers)!.GetValue(shown)!
                == shown.RectangleToClient(windowBounds), $"only the menu is selected at {panelPoint}");
        }
        finally
        {
            shown?.Dispose();
            try
            {
                Pump(150);
                if (kind == ShellPanelKind.TrayOverflow)
                {
                    if (TrayVisible()) Toggle(true);
                }
                else if (active?.StillForeground == true) Toggle(false);
            }
            finally { Cursor.Position = cursor; }
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);
}
