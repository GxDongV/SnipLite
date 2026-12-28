namespace SnipLite.Plugins;

/// <summary>Shows only contextual options and recognition results below the shared command row.</summary>
internal sealed class PreviewToolbar : Control
{
    internal AnnotationBar Bar { get; } = new() { DockedOptions = true };
    internal event Action<string>? Command;
    private readonly ToolTip _hint = new();
    internal bool ShowRecognitionHints = true;
    internal bool ShowToolbarHints = true;

    public PreviewToolbar()
    {
        DoubleBuffered = true;
        TabStop = false;
        ResizeRedraw = true;
    }

    internal void RefreshBar()
    {
        if (Width < 1) return;
        Bar.Scale = DeviceDpi / 96f;
        Bar.Layout(Rectangle.Empty, ClientSize);
        Height = Bar.Bounds.Height;
        _hint.SetToolTip(this, "");
        Invalidate();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); RefreshBar(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); RefreshBar(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Bar.Render(e.Graphics);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Bar.NumberEditor?.Finish();
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Bar.PressedItem = Bar.HitTest(e.Location);
        if (Bar.PressedItem is "opacity" or "strength") Bar.SetSlider(Bar.PressedItem, e.Location);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Bar.PressedItem is "opacity" or "strength")
        {
            Bar.SetSlider(Bar.PressedItem, e.Location);
            Invalidate();
            return;
        }
        var item = Bar.HitTest(e.Location);
        Cursor = item switch { null => Cursors.Default, "stepstart" => Cursors.IBeam, _ => Cursors.Hand };
        var hint = item switch
        {
            "close" => UiText.T(ShowRecognitionHints ? "Esc 关闭" : "关闭"),
            null => Bar.DisplayStatus,
            _ => AnnotationBar.Hint(item, Bar.OcrMode, ShowToolbarHints)
        };
        if (item == Bar.HoveredItem && _hint.GetToolTip(this) == hint) return;
        Bar.HoveredItem = item;
        _hint.SetToolTip(this, hint);
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Bar.NumberEditor?.Wheel(e.Location, e.Delta) != true) { base.OnMouseWheel(e); return; }
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Bar.HoveredItem = null;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var item = Bar.PressedItem;
        Bar.PressedItem = null;
        Invalidate();
        if (item is null || e.Button != MouseButtons.Left) return;
        if (item is "opacity" or "strength" || Bar.HitTest(e.Location) == item) Command?.Invoke(item);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) Bar.PressedItem = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _hint.Dispose();
        base.Dispose(disposing);
    }
}
