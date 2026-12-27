using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SnipLite;

// Start can occupy a shell layer above HWND_TOPMOST. The foreground search
// window and the window containing the actual tiles can be different HWNDs.
internal sealed class StartMenuSnapshot
{
    private readonly nint _foreground;
    private readonly Task<Rectangle[]>? _pending;
    private const int PreparationBudgetMs = 300;
    private readonly long _started = Stopwatch.GetTimestamp();
    internal Rectangle Bounds { get; private set; }
    internal Rectangle[] Elements { get; private set; } = [];

    private StartMenuSnapshot(nint foreground, Rectangle bounds, bool detectWindows, bool detectElements)
    {
        _foreground = foreground;
        // Some Start hosts cover the whole work area. Only their visible panel
        // should override desktop hits, even when the pointer starts outside it.
        if (!bounds.Contains(Screen.FromHandle(foreground).WorkingArea)) Bounds = bounds;
        if (!detectElements && (!detectWindows || !Bounds.IsEmpty)) return;
        var center = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
        var content = GetAncestor(WindowFromPoint(center), 2);
        if (content == 0 || !IsShellHost(content)) content = foreground;
        _pending = Task.Run(() => NativeUiAutomation.SnapshotElements(content, bounds, detectElements));
    }

    internal static StartMenuSnapshot? TryCreate(bool detectWindows, bool detectElements)
    {
        var foreground = Win32.GetForegroundWindow();
        if (foreground == 0 || !IsShellHost(foreground) || !LauncherVisible() || Win32.GetForegroundWindow() != foreground ||
            !GetWindowRect(foreground, out var rect)) return null;
        var bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        if (bounds.Width <= 1 || bounds.Height <= 1) return null;
        return new(foreground, bounds, detectWindows, detectElements);
    }

    private static bool IsShellHost(nint window)
    {
        var name = new StringBuilder(64);
        if (GetClassName(window, name, name.Capacity) == 0 || name.ToString() != "Windows.UI.Core.CoreWindow")
            return false;
        GetWindowThreadProcessId(window, out var pid);
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.ProcessName is "StartMenuExperienceHost" or "SearchHost" or "SearchApp";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    internal async Task PrepareAsync()
    {
        if (_pending == null) return;
        var remaining = PreparationBudgetMs - (int)Stopwatch.GetElapsedTime(_started).TotalMilliseconds;
        if (!_pending.IsCompleted && remaining > 0) await Task.WhenAny(_pending, Task.Delay(remaining));
        if (!_pending.IsCompletedSuccessfully) return;
        Elements = _pending.Result;
        if (Bounds.IsEmpty && Elements.Length > 0)
        {
            // Bounds are sorted by area. Ignore child fragments outside the
            // largest panel, including controls on another shell surface.
            Bounds = Elements[^1];
            Elements = Elements.Where(area => area != Bounds && Bounds.Contains(area)).ToArray();
        }
    }

    internal bool StillForeground => Win32.GetForegroundWindow() == _foreground && LauncherVisible()
        && Win32.GetForegroundWindow() == _foreground;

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
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out int processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder name, int length);
}
