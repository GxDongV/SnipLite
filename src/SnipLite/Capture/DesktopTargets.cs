using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SnipLite;

internal sealed class DesktopTargets
{
    internal readonly record struct NativeHit(IntPtr Window, IntPtr Child, Rectangle WindowBounds, Rectangle Bounds);
    private readonly record struct ChildCandidate(IntPtr Handle, Rectangle Bounds);
    private const int MaxChildDepth = 32;
    private const uint NextSibling = 2;
    private const uint FirstChild = 5;
    private const int ExtendedFrameBounds = 9;

    private readonly List<(IntPtr Handle, Rectangle Bounds)> _windows = new();
    private readonly ConcurrentDictionary<IntPtr, Dictionary<IntPtr, ChildCandidate[]>> _preparedChildren = new();
    private readonly ShellPanelSnapshot? _shellPanel;
    public DesktopTargets(ShellPanelSnapshot? panel = null)
    {
        _shellPanel = panel;
        EnumWindows((handle, _) =>
        {
            if (handle == panel?.Window) return true;
            if (!IsWindowVisible(handle) || IsIconic(handle)) return true;
            // Floating overlays (including CEF overlays used by desktop tools)
            // can cover the entire monitor while allowing mouse input through.
            // They must not hide the real application in the snapshot's Z-order.
            if ((GetWindowLongPtr(handle, -20).ToInt64() & 0x20) != 0) return true;
            if (DwmGetWindowAttribute(handle, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            // DWM supplies the visible frame in screen pixels without the invisible resize border.
            if ((DwmGetWindowAttribute(handle, ExtendedFrameBounds, out RECT rect, Marshal.SizeOf<RECT>()) != 0
                || rect.Right <= rect.Left || rect.Bottom <= rect.Top) && !GetWindowRect(handle, out rect))
                return true;
            var bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            if (bounds.Width > 1 && bounds.Height > 1) _windows.Add((handle, bounds));
            return true;
        }, IntPtr.Zero);
    }

    internal void PrepareChildren(Point pointer, CancellationToken cancellationToken)
    {
        var timer = Stopwatch.StartNew();
        var remaining = 4096;
        bool HasBudget() => !cancellationToken.IsCancellationRequested && remaining > 0 && timer.ElapsedMilliseconds < 250;

        // Make the window beneath the initial pointer available first, then prepare the rest in Z-order.
        foreach (var (window, bounds) in _windows.OrderByDescending(window => window.Bounds.Contains(pointer)))
        {
            if (!HasBudget()) return;
            var snapshot = new Dictionary<IntPtr, ChildCandidate[]>();
            if (ReadChildren(window, bounds, 0)) _preparedChildren.TryAdd(window, snapshot);

            bool ReadChildren(IntPtr parent, Rectangle parentBounds, int depth)
            {
                if (depth >= MaxChildDepth) return true;
                var children = new List<ChildCandidate>();
                for (var child = Win32.GetWindow(parent, FirstChild); child != IntPtr.Zero;
                    child = Win32.GetWindow(child, NextSibling))
                {
                    if (!HasBudget()) return false;
                    remaining--;
                    if (!IsWindowVisible(child) || !GetWindowRect(child, out var rect)) continue;
                    var bounds = Rectangle.Intersect(parentBounds, Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom));
                    if (bounds.Width <= 1 || bounds.Height <= 1) continue;
                    children.Add(new ChildCandidate(child, bounds));
                    if (!ReadChildren(child, bounds, depth + 1)) return false;
                }
                if (children.Count > 0) snapshot[parent] = children.ToArray();
                return true;
            }
        }
    }

    public NativeHit NativeAt(Point point, bool elements, ISet<Rectangle>? candidates = null)
    {
        if (_shellPanel is { } shell && shell.PanelAt(point) is { } panel)
        {
            var best = panel;
            if (elements)
            {
                candidates?.Add(panel);
                foreach (var area in shell.Elements)
                {
                    if (!area.Contains(point)) continue;
                    candidates?.Add(area);
                    if (best == panel) best = area;
                }
            }
            // A frozen hit has no live HWND to query after the shell closes.
            return new NativeHit(0, 0, panel, best);
        }
        var window = _windows.FirstOrDefault(window => window.Bounds.Contains(point));
        if (window.Handle == IntPtr.Zero) return default;
        if (!elements) return new NativeHit(window.Handle, window.Handle, window.Bounds, window.Bounds);
        _preparedChildren.TryGetValue(window.Handle, out var snapshot);
        var bounds = NativeChildBounds(window.Handle, point, window.Bounds, out var child, candidates, snapshot);
        return new NativeHit(window.Handle, child, window.Bounds, bounds);
    }

    public static Rectangle AccessibleAt(NativeHit hit, Point point, ISet<Rectangle> candidates)
    {
        // Some providers expose hit testing only from their own native content
        // HWND. Query it as well as the top-level window, without hitting the overlay.
        var best = AccessibleBounds(hit.Child, point, hit.WindowBounds, hit.Bounds, candidates);
        if (hit.Child != hit.Window) best = AccessibleBounds(hit.Window, point, hit.WindowBounds, best, candidates);
        return best;
    }

    internal string Describe(Point point) => string.Join("; ", _windows.Where(window => window.Bounds.Contains(point)).Take(6).Select(window =>
    {
        var name = new System.Text.StringBuilder(128); GetClassName(window.Handle, name, name.Capacity);
        GetWindowThreadProcessId(window.Handle, out var process);
        return $"{name} pid={process} bounds={window.Bounds} ex={GetWindowLongPtr(window.Handle, -20):X}";
    }));
    private static Rectangle AccessibleBounds(IntPtr handle, Point point, Rectangle window, Rectangle best, ISet<Rectangle>? candidates)
    {
        try
        {
            var iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
            if (AccessibleObjectFromWindow(handle, 0xFFFFFFFC, ref iid, out var accessible) != 0 || accessible is null) return best;
            var visited = new HashSet<object>(ReferenceEqualityComparer.Instance) { accessible };
            try
            {
                for (var i = 0; i < 16; i++)
                {
                    var hit = accessible.accHitTest(point.X, point.Y);
                    var child = hit as Accessibility.IAccessible;
                    var hasChild = child is not null && !ReferenceEquals(child, accessible);
                    if (!hasChild || candidates is not null)
                    {
                        try
                        {
                            accessible.accLocation(out var x, out var y, out var width, out var height, hit is int id ? id : 0);
                            var candidate = Rectangle.Intersect(new Rectangle(x, y, width, height), window);
                            if (candidate.Contains(point) && candidate.Width > 1 && candidate.Height > 1)
                            {
                                candidates?.Add(candidate);
                                if (!hasChild && (long)candidate.Width * candidate.Height < (long)best.Width * best.Height)
                                    best = candidate;
                            }
                        }
                        catch (COMException) when (hasChild) { }
                    }
                    if (!hasChild || !visited.Add(child!)) break;
                    accessible = child!;
                }
            }
            finally { foreach (var item in visited) if (Marshal.IsComObject(item)) Marshal.ReleaseComObject(item); }
        }
        catch { }
        return best;
    }
    private static Rectangle NativeChildBounds(IntPtr root, Point point, Rectangle window, out IntPtr childHandle,
        ISet<Rectangle>? candidates, Dictionary<IntPtr, ChildCandidate[]>? snapshot)
    {
        childHandle = root;
        var current = root; var best = window;
        candidates?.Add(window);
        for (var depth = 0; depth < MaxChildDepth; depth++)
        {
            var child = snapshot is null
                ? LiveChild(current, point, best)
                : snapshot.TryGetValue(current, out var children)
                    ? Array.Find(children, candidate => candidate.Bounds.Contains(point))
                    : default;
            if (child.Handle == IntPtr.Zero) break;
            candidates?.Add(child.Bounds);
            best = child.Bounds;
            current = childHandle = child.Handle;
        }
        return best;
    }

    private static ChildCandidate LiveChild(IntPtr parent, Point point, Rectangle parentBounds)
    {
        var local = new POINT { X = point.X, Y = point.Y };
        if (!ScreenToClient(parent, ref local)) return default;
        // Disabled controls and transparent containers are also valid capture targets.
        var child = ChildWindowFromPointEx(parent, local, 0x0001);
        if (child == IntPtr.Zero || child == parent || !GetWindowRect(child, out var rect)) return default;
        var bounds = Rectangle.Intersect(parentBounds, Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom));
        return bounds.Width > 1 && bounds.Height > 1 && bounds.Contains(point) ? new ChildCandidate(child, bounds) : default;
    }
    private delegate bool EnumProc(IntPtr window, IntPtr parameter);
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr window, ref POINT point);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int length);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern IntPtr ChildWindowFromPointEx(IntPtr window, POINT point, uint flags);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT rect);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out RECT value, int size);
    [DllImport("oleacc.dll")] private static extern int AccessibleObjectFromWindow(IntPtr window, uint objectId, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible? accessible);
}

internal sealed class CaptureKeyboardHook : IDisposable
{
    private readonly AppSettings _settings;
    private readonly IntPtr _window;
    private readonly HookProc _callback;
    private readonly IntPtr _hook;
    public CaptureKeyboardHook(IntPtr window, AppSettings settings)
    {
        _window = window; _settings = settings; _callback = Filter;
        _hook = SetWindowsHookEx(13, _callback, GetModuleHandle(null), 0);
    }
    private IntPtr Filter(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && GetForegroundWindow() == _window)
        {
            var key = Marshal.ReadInt32(data);
            var flags = Marshal.ReadInt32(data, 8);
            if (key == 0x5B && _settings.BlockLeftWindows || key == 0x5C && _settings.BlockRightWindows
                || key == 'C' && _settings.IgnoreInjectedCopy && (flags & 0x10) != 0 && (GetAsyncKeyState(0x11) & 0x8000) != 0)
                return new IntPtr(1);
        }
        return CallNextHookEx(_hook, code, message, data);
    }
    public void Dispose() { if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook); }
    private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint threadId);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
}
