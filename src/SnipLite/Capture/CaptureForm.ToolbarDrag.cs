namespace SnipLite;

internal sealed partial class CaptureForm
{
    private sealed record ToolbarDrag(Point Pointer, Point Origin, Point? Previous)
    {
        internal bool Started { get; set; }
    }

    private ToolbarDrag? _toolbarDrag;

    private bool OverToolbarHandle(Point point) => _barVisible && _bar.DragHandle.Contains(point);

    private void UpdateHandleHover(bool hover)
    {
        if (_bar.HandleHovered == hover) return;
        _bar.HandleHovered = hover;
        if (!_bar.DragHandle.IsEmpty) Invalidate(_bar.DragHandle);
    }

    private bool BeginToolbarDrag(Point point)
    {
        if (!OverToolbarHandle(point)) return false;
        _toolbarDrag = new ToolbarDrag(point, _bar.MainBounds.Location, _bar.ManualLocation);
        _bar.HandlePressed = true;
        _toolTip.Hide(this);
        UpdateToolbarPointer(null, null);
        Capture = true;
        Cursor = Cursors.SizeAll;
        Invalidate(_bar.DragHandle);
        return true;
    }

    private void MoveToolbar(Point point)
    {
        if (_toolbarDrag is not { } drag) return;
        var delta = point - (Size)drag.Pointer;
        if (!drag.Started)
        {
            var threshold = SystemInformation.DragSize;
            if (Math.Abs(delta.X) < threshold.Width && Math.Abs(delta.Y) < threshold.Height) return;
            drag.Started = true;
        }
        var next = _bar.ClampLocation(drag.Origin + (Size)delta);
        if (next == _bar.ManualLocation) return;
        // Move the child window before painting. Moving it inside WM_PAINT leaves the
        // previous translation row clipped out of the parent's buffered repaint.
        using var damage = new Region(ToolbarPaintBounds());
        _bar.ManualLocation = next;
        LayoutCaptureToolbar();
        damage.Union(ToolbarPaintBounds());
        Invalidate(damage);
        Update();
    }

    private Rectangle ToolbarPaintBounds()
    {
        var bounds = _bar.Bounds;
        if (TranslationVisible) bounds = Rectangle.Union(bounds, _translationPanel!.Bounds);
        return Rectangle.Inflate(bounds, 2, 2);
    }

    private void LayoutCaptureToolbar()
    {
        _bar.AttachedPanelHeight = _pluginPanel is { IsDisposed: false } panel ? panel.Height : TranslationVisible ? _translationPanel!.Height : 0;
        _bar.HiddenButtons = _settings.HiddenToolbarButtons;
        _bar.ButtonOrder = _settings.ToolbarButtonOrder;
        _bar.PluginButtons = PluginButtons;
        var screenSelection = _selection;
        screenSelection.Offset(_virtual.Location);
        var work = LocalTarget(Screen.FromRectangle(screenSelection).WorkingArea);
        if (work.Width <= 0 || work.Height <= 0) work = new Rectangle(Point.Empty, _virtual.Size);
        _bar.Layout(_selection, work.Size, work.Location);
        LayoutTranslationPanel();
        PositionPluginPanel();
    }

    private void EndToolbarDrag(bool cancel)
    {
        if (_toolbarDrag is not { } drag) return;
        _toolbarDrag = null;
        _bar.HandlePressed = false;
        if (Capture) Capture = false;
        if (_finished || IsDisposed || Disposing) return;
        if (cancel && drag.Started) _bar.ManualLocation = drag.Previous;
        if (drag.Started) Invalidate();
        else Invalidate(_bar.DragHandle);
        UpdateHandleHover(OverToolbarHandle(_cursor));
        UpdateCursor();
    }
}
