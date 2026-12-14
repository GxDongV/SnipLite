using System.Runtime.InteropServices;
using SnipLite;
using SnipLite.Plugin.Abstractions;
using SnipLite.Plugins;
using UIA = Interop.UIAutomationClient;

namespace SnipLiteChecks;

internal static partial class Program
{
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint hwnd, uint flag);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindow(string name, string? title);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint x, uint y, uint data, nint extra);

    // Opt-in interactive check. Only click our own window or its single matching Explorer button.
    private static void WindowTaskbar()
    {
        static void Pump(int ms)
        {
            var end = Environment.TickCount64 + ms;
            do { Application.DoEvents(); Thread.Sleep(10); } while (Environment.TickCount64 < end);
        }
        static void Click(Point point, nint root)
        {
            var target = WindowFromPoint(point);
            for (var attempt = 0; attempt < 30; attempt++)
            {
                if (GetAncestor(target, 2) == root)
                {
                    Cursor.Position = point;
                    Pump(30);
                    if (Cursor.Position == point && GetAncestor(WindowFromPoint(point), 2) == root) break;
                }
                Pump(100);
                target = WindowFromPoint(point);
            }
            target = WindowFromPoint(point);
            Check(root != 0 && GetAncestor(target, 2) == root && Cursor.Position == point, $"test target at {point} is unobstructed");
            mouse_event(2, 0, 0, 0, 0);
            try { Pump(20); }
            finally { mouse_event(4, 0, 0, 0, 0); }
            Pump(620);
        }
        var shell = FindWindow("Shell_TrayWnd", null);
        var uia = (UIA.IUIAutomation)new UIA.CUIAutomation8();
        Rectangle TaskButton(string title)
        {
            var bar = uia.ElementFromHandle(shell);
            var items = bar.FindAll(UIA.TreeScope.TreeScope_Descendants, uia.CreateTrueCondition());
            var found = new List<Rectangle>();
            for (int i = 0; i < items.Length; i++)
            {
                var item = items.GetElement(i);
                if (!(item.CurrentAutomationId ?? "").EndsWith(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) continue;
                var r = item.CurrentBoundingRectangle;
                if (item.CurrentIsOffscreen == 0)
                    found.Add(Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom));
            }
            Check(found.Count == 1, $"one visible Explorer button for {title}");
            return found.Single();
        }
        void Exercise(FluentWindow form, string kind)
        {
            form.Show();
            form.TopMost = false;
            form.TopMost = true;
            form.BringToFront();
            form.Activate();
            Pump(700);
            var initial = form.Bounds;
            Check(form.ShowInTaskbar && form.MinimizeBox, "taskbar and minimize are enabled");
            void ClickButton(Button button) =>
                Click(button.PointToScreen(new Point(button.Width / 2, button.Height / 2)), form.Handle);
            TaskButton(form.Text);
            foreach (var state in new[] { FormWindowState.Normal, FormWindowState.Maximized })
            {
                if (state == FormWindowState.Maximized) ClickButton(form.TitleBar.Maximize);
                Check(form.WindowState == state, $"{kind} starts {state}");
                ClickButton(form.TitleBar.Minimize);
                Check(IsIconic(form.Handle) && form.WindowState == FormWindowState.Minimized, $"{kind} minimize from {state}");
                var bounds = TaskButton(form.Text);
                using var shot = new Bitmap(bounds.Width, bounds.Height);
                using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                shot.Save(Path.Combine(AppContext.BaseDirectory, $"taskbar-{kind}-{state}.png"));
                Click(new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2), shell);
                Check(!IsIconic(form.Handle) && form.WindowState == state && Form.ActiveForm == form,
                    $"{kind} taskbar restores {state}");
                Console.WriteLine($"{kind} {state} -> Minimized -> {form.WindowState}");
            }
            ClickButton(form.TitleBar.Maximize);
            Check(form.Bounds == initial, $"{kind} restores initial bounds");
            ClickButton(form.TitleBar.CloseButton);
            Check(form.IsDisposed, $"{kind} closes by mouse");
            Pump(400);
        }
        var cursor = Cursor.Position;
        try
        {
            var settings = new AppSettings { DisplayLanguage = "zh-CN" };
            using var prefs = new PreferencesForm(settings, 0);
            Exercise(prefs, "preferences");
            using var image = new PluginImage(new Bitmap(500, 300));
            using var viewer = new PluginHostServices(settings, (_, _) => { }).CreatePreview(image, "SnipLite-test.png");
            Exercise(viewer, "viewer");
        }
        finally { Cursor.Position = cursor; }
    }
}
