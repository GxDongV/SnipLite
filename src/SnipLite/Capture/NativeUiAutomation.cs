using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UIA = Interop.UIAutomationClient;

namespace SnipLite;

/// <summary>Capture-session cache of UI Automation control geometry.</summary>
internal sealed class NativeUiAutomation : IDisposable
{
    private const int BoundsProperty = 30001;
    private const int OffscreenProperty = 30022;
    private const int ControlTypeProperty = 30003;
    private const int QueryBudgetMs = 120;
    private const int NodeLimit = 4096;
    private static readonly SemaphoreSlim Slots = new(2, 2);

    private sealed class Control(Rectangle bounds, UIA.IUIAutomationElement? element, bool structural = false)
    {
        public Rectangle Bounds { get; } = bounds;
        public bool Structural { get; } = structural;
        public UIA.IUIAutomationElement? Element { get; set; } = element;
        public volatile Control[]? Children;
    }

    private readonly ConcurrentDictionary<IntPtr, Control> _roots = new();
    private readonly object _worker = new();
    private volatile bool _closed;
    private int _nodeCount;
    private UIA.IUIAutomation2? _automation;
    private UIA.IUIAutomationCacheRequest? _request;

    public Rectangle CachedBounds(IntPtr handle, Point point, ISet<Rectangle>? candidates, out bool complete)
    {
        complete = false;
        return _roots.TryGetValue(handle, out var root)
            ? Hit(root, point, candidates, null, out complete)
            : Rectangle.Empty;
    }

    public Rectangle Bounds(IntPtr handle, Point point, Rectangle window, ISet<Rectangle> candidates)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.MTA || !Slots.Wait(0))
            return Rectangle.Empty;

        try
        {
            lock (_worker)
            {
                if (_closed) return Rectangle.Empty;
                var root = _roots.GetOrAdd(handle, _ => new Control(window, null));
                var started = Stopwatch.GetTimestamp();
                Control[]? Expand(Control control)
                {
                    var remaining = QueryBudgetMs - (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                    if (_closed || remaining <= 0 || _nodeCount >= NodeLimit) return null;
                    return LoadChildren(handle, control, window, remaining);
                }

                return Hit(root, point, candidates, Expand, out _);
            }
        }
        finally
        {
            Slots.Release();
        }
    }

    private static Rectangle Hit(Control root, Point point, ISet<Rectangle>? path,
        Func<Control, Control[]?>? expand, out bool complete)
    {
        var current = root;
        for (var depth = 0; depth < 32; depth++)
        {
            path?.Add(current.Bounds);
            var children = current.Children ?? expand?.Invoke(current);
            if (children is null) break;

            Control? child = null;
            // Later siblings generally cover earlier ones. Prefer a distinct
            // control over a layout-only sibling with the parent's full bounds.
            for (int i = children.Length - 1; i >= 0; i--)
            {
                var candidate = children[i];
                if (!candidate.Bounds.Contains(point)) continue;
                child ??= candidate;
                if (candidate.Structural && candidate.Bounds == current.Bounds) continue;
                child = candidate;
                break;
            }

            if (child is null)
            {
                complete = true;
                return current.Bounds;
            }
            current = child;
        }

        complete = false;
        return current.Bounds;
    }

    private Control[]? LoadChildren(IntPtr handle, Control control, Rectangle window, int timeout)
    {
        UIA.IUIAutomationElement? batch = null;
        UIA.IUIAutomationElementArray? children = null;
        var loaded = new List<Control>();
        try
        {
            _automation ??= (UIA.IUIAutomation2)new UIA.CUIAutomation8();
            if (_request is null)
            {
                var request = _automation.CreateCacheRequest();
                try
                {
                    request.TreeScope = UIA.TreeScope.TreeScope_Children;
                    var filter = _automation.ControlViewCondition;
                    try { request.TreeFilter = filter; }
                    finally { Release(filter); }
                    request.AddProperty(BoundsProperty);
                    request.AddProperty(OffscreenProperty);
                    request.AddProperty(ControlTypeProperty);
                    _request = request;
                }
                catch
                {
                    Release(request);
                    throw;
                }
            }

            _automation.ConnectionTimeout = (uint)timeout;
            _automation.TransactionTimeout = (uint)timeout;
            batch = control.Element is { } element
                ? element.BuildUpdatedCache(_request)
                : _automation.ElementFromHandleBuildCache(handle, _request);
            children = batch?.GetCachedChildren();
            var count = children?.Length ?? 0;
            if (count > NodeLimit - _nodeCount) return null;
            for (var i = 0; i < count && !_closed; i++)
            {
                var child = children!.GetElement(i);
                try
                {
                    if (child.CachedIsOffscreen != 0) continue;
                    var edges = child.CachedBoundingRectangle;
                    var bounds = Rectangle.Intersect(window, Rectangle.FromLTRB(edges.left, edges.top, edges.right, edges.bottom));
                    if (bounds.Width <= 1 || bounds.Height <= 1) continue;

                    var kind = child.CachedControlType;
                    loaded.Add(new Control(bounds, child, kind is 50026 or 50033)); // Group or Pane
                    child = null!;
                }
                finally { Release(child); }
            }

            if (_closed) return null;
            var snapshot = loaded.ToArray();
            control.Children = snapshot;
            _nodeCount += snapshot.Length;
            loaded.Clear();
            Release(control.Element);
            control.Element = null;
            return snapshot;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            return null;
        }
        finally
        {
            foreach (var child in loaded) Release(child.Element);
            Release(children);
            Release(batch);
        }
    }

    // Transient shell surfaces disappear on activation. Read geometry in a
    // single provider request and never keep the live UIA elements on the form.
    internal static Rectangle[] SnapshotElements(nint handle, Rectangle window)
    {
        if (!Slots.Wait(0)) return [];
        UIA.IUIAutomation2? automation = null;
        UIA.IUIAutomationElement? root = null;
        UIA.IUIAutomationCacheRequest? request = null;
        UIA.IUIAutomationCondition? filter = null;
        UIA.IUIAutomationElementArray? children = null;
        try
        {
            automation = (UIA.IUIAutomation2)new UIA.CUIAutomation8();
            automation.ConnectionTimeout = QueryBudgetMs;
            automation.TransactionTimeout = QueryBudgetMs;
            root = automation.ElementFromHandle(handle);
            if (root == null) return [];
            request = automation.CreateCacheRequest();
            request.AutomationElementMode = UIA.AutomationElementMode.AutomationElementMode_None;
            request.AddProperty(BoundsProperty);
            request.AddProperty(OffscreenProperty);
            filter = automation.ControlViewCondition;
            children = root.FindAllBuildCache(UIA.TreeScope.TreeScope_Descendants, filter, request);
            var count = Math.Min(children?.Length ?? 0, NodeLimit);
            var areas = new HashSet<Rectangle>();
            for (var i = 0; i < count; i++)
            {
                var child = children!.GetElement(i);
                try
                {
                    if (child.CachedIsOffscreen != 0) continue;
                    var edges = child.CachedBoundingRectangle;
                    var bounds = Rectangle.FromLTRB(edges.left, edges.top, edges.right, edges.bottom);
                    if (bounds.Width >= 4 && bounds.Height >= 4 && window.Contains(bounds) && bounds != window)
                        areas.Add(bounds);
                }
                finally { Release(child); }
            }
            return areas.OrderBy(area => (long)area.Width * area.Height).ToArray();
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException)
        {
            return [];
        }
        finally
        {
            Release(children);
            Release(filter);
            Release(request);
            Release(root);
            Release(automation);
            Slots.Release();
        }
    }

    // Never send keystrokes or WM_CLOSE to the window under the pointer.
    internal static void DismissPanel(ShellPanelSnapshot panel, CancellationToken token)
    {
        if (token.IsCancellationRequested || !panel.CanDismiss) return;
        Slots.Wait(token);
        UIA.IUIAutomation2? automation = null;
        UIA.IUIAutomationElement? root = null;
        UIA.IUIAutomationWindowPattern? pattern = null;
        try
        {
            automation = (UIA.IUIAutomation2)new UIA.CUIAutomation8();
            automation.ConnectionTimeout = automation.TransactionTimeout = QueryBudgetMs;
            root = automation.ElementFromHandle(panel.Window);
            const int windowPattern = 10009;
            pattern = root?.GetCurrentPattern(windowPattern) as UIA.IUIAutomationWindowPattern;
            if (!token.IsCancellationRequested && panel.CanDismiss) pattern?.Close();
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException) { }
        finally
        {
            Release(pattern);
            Release(root);
            Release(automation);
            Slots.Release();
        }
    }

    private static void Release(object? value)
    {
        if (value is not null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
    }

    public void Dispose()
    {
        if (_closed) return;
        _closed = true;
        // An in-flight provider can block. Let it return on the MTA before
        // releasing the control tree, without holding up the capture window.
        _ = Task.Run(() =>
        {
            lock (_worker)
            {
                foreach (var root in _roots.Values) ReleaseTree(root);
                _roots.Clear();
                Release(_request);
                Release(_automation);
            }
        });

        static void ReleaseTree(Control control)
        {
            Release(control.Element);
            if (control.Children is { } children)
                foreach (var child in children) ReleaseTree(child);
        }
    }
}
