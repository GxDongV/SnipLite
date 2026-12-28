using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SnipLite;

// A frozen foreground flyout can span multiple panels, or use a second HWND
// for its contents. No titles, control text or live UIA objects are retained.
internal sealed class ShellPanelSnapshot
{
    private const int PreparationBudgetMs = 300;
    private readonly long _started = Stopwatch.GetTimestamp();
    private Task<Rectangle[]>? _pending;
    private readonly bool _detectElements;
    private readonly uint _thread;
    private readonly uint _band;
    private readonly Rectangle _bounds;
    internal nint Window { get; }
    internal Rectangle[] Panels { get; private set; } = [];
    internal Rectangle[] Elements { get; private set; } = [];

    // GetWindowBand is an optional, undocumented read-only query. Only system
    // flyout bands qualify for dismissal, never the ordinary desktop or lock UI.
    private const uint Desktop = 1, Notification = 4, Launcher = 6, Edge = 7, Search = 13;
    private static uint Band(nint window)
    {
        try { return GetWindowBand(window, out var band) ? band : 0; }
        catch (EntryPointNotFoundException) { return 0; }
    }

    internal static ShellPanelSnapshot? TryCreate(bool detectWindows, bool detectElements)
    {
        var window = Win32.GetForegroundWindow();
        const uint popup = 0x80000000, caption = 0x00C00000, topmost = 8;
        if (window == 0 || (GetWindowLongW(window, -16) & (popup | caption)) != popup) return null;
        var style = GetWindowLongW(window, -20);
        if ((style & topmost) == 0 || !IsWindowVisible(window)) return null;

        var thread = GetWindowThreadProcessId(window, out var process);
        var band = Band(window);
        if (band == Desktop)
        {
            // Ordinary taskbar flyouts can need a geometry snapshot too.
            const uint toolWindow = 0x80, noRedirectionBitmap = 0x200000, required = toolWindow | noRedirectionBitmap;
            GetWindowThreadProcessId(GetShellWindow(), out var shell);
            if (shell == 0 || process != shell || (style & required) != required) return null;
        }
        else if (band is not (Notification or Launcher or Edge or Search) && !(band == 0 && LauncherVisible()))
            return null;

        if (thread == 0 || !GetWindowRect(window, out var rect) || Win32.GetForegroundWindow() != window) return null;
        var bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        if (bounds.Width <= 1 || bounds.Height <= 1) return null;
        return new(window, thread, band, bounds, detectWindows, detectElements);
    }

    private ShellPanelSnapshot(nint window, uint thread, uint band, Rectangle bounds, bool detectWindows, bool detectElements)
    {
        Window = window;
        _thread = thread;
        _band = band;
        _bounds = bounds;
        _detectElements = detectElements;
        if (!detectWindows && !detectElements) return;

        // A host covering an entire edge can have transparent gaps. Its first
        // UIA child can be a DPI-scaled wrapper, so read the descendants once.
        var work = Screen.FromHandle(window).WorkingArea;
        if (bounds.Height < work.Height && bounds.Width < work.Width) Panels = [bounds];
        if (!detectElements && Panels.Length > 0) return;
        var center = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
        var content = GetAncestor(WindowFromPoint(center), 2);
        if (content == 0 || band == Desktop || Band(content) != band) content = window;
        _pending = Task.Run(() => NativeUiAutomation.SnapshotElements(content, bounds));
    }

    internal async Task PrepareAsync()
    {
        var pending = _pending;
        _pending = null;
        if (pending == null) return;
        var remaining = PreparationBudgetMs - (int)Stopwatch.GetElapsedTime(_started).TotalMilliseconds;
        if (!pending.IsCompleted && remaining > 0) await Task.WhenAny(pending, Task.Delay(remaining));
        if (!pending.IsCompletedSuccessfully) return;
        var areas = pending.Result;
        if (Panels.Length == 0) Panels = VisiblePanels(_bounds, areas);
        if (_detectElements)
            Elements = areas.Where(area => Panels.Any(panel => panel != area && panel.Contains(area))).ToArray();
    }

    // Work from the largest rectangles down. Only include separate surfaces,
    // not their nested controls or the transparent wrapper at the host origin.
    internal static Rectangle[] VisiblePanels(Rectangle host, Rectangle[] areas)
    {
        var panels = new List<Rectangle>();
        var vertical = host.Height >= host.Width;
        var minimumSpan = (vertical ? host.Width : host.Height) * .75;
        for (var i = areas.Length - 1; i >= 0; i--)
        {
            var area = areas[i];
            if (area.Location == host.Location || (vertical ? area.Width : area.Height) < minimumSpan ||
                panels.Any(panel => panel.IntersectsWith(area))) continue;
            panels.Add(area);
        }
        return panels.ToArray();
    }

    internal Rectangle? PanelAt(Point point)
    {
        foreach (var panel in Panels)
            if (panel.Contains(point)) return panel;
        return null;
    }

    internal bool StillForeground => Win32.GetForegroundWindow() == Window && IsWindowVisible(Window)
        && GetWindowThreadProcessId(Window, out _) == _thread && Band(Window) == _band;

    internal bool CanDismiss => _band is Notification or Edge or Search && StillForeground;

    internal async Task ActivateAsync(nint capture, CancellationToken token)
    {
        if (token.IsCancellationRequested || !StillForeground || Win32.SetForegroundWindow(capture)) return;
        var current = GetWindowThreadProcessId(capture, out _);
        if (current != _thread && !IsHungAppWindow(Window) && AttachThreadInput(current, _thread, true))
        {
            try { if (StillForeground && Win32.SetForegroundWindow(capture)) return; }
            finally { AttachThreadInput(current, _thread, false); }
        }
        if (token.IsCancellationRequested || !StillForeground) return;
        if (CanDismiss)
        {
            await Task.Run(() => NativeUiAutomation.DismissPanel(this, token)).WaitAsync(token);
        }
        else if ((_band is Launcher or 0) && LauncherVisible() && StillForeground && !token.IsCancellationRequested)
        {
            // Compatibility fallback for the launcher without a WindowPattern.
            // SC_TASKLIST toggles it, so only use it when Windows confirms it is open.
            const int wmSysCommand = 0x0112, scTaskList = 0xF130;
            DefWindowProcW(capture, wmSysCommand, scTaskList, 0);
        }
    }

    private static bool LauncherVisible()
    {
        IAppVisibility? visibility = null;
        try
        {
            visibility = (IAppVisibility)new AppVisibility();
            return visibility.IsLauncherVisible(out var visible) == 0 && visible;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            return false;
        }
        finally { if (visibility != null) Marshal.ReleaseComObject(visibility); }
    }

    [ComImport, Guid("7E5FE3D9-985F-4908-91F9-EE19F9FD1514")]
    private class AppVisibility { }

    [ComImport, Guid("2246EA2D-CAEA-4444-A3C4-6DE827E44313"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAppVisibility
    {
        [PreserveSig] int GetAppVisibilityOnMonitor(nint monitor, out int mode);
        [PreserveSig] int IsLauncherVisible([MarshalAs(UnmanagedType.Bool)] out bool visible);
    }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out Win32.RECT bounds);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsHungAppWindow(nint window);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint source, uint target, bool attach);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out int processId);
    [DllImport("user32.dll")] private static extern bool GetWindowBand(nint window, out uint band);
    [DllImport("user32.dll")] private static extern uint GetWindowLongW(nint window, int index);
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern nint DefWindowProcW(nint window, int message, nint wparam, nint lparam);
}
