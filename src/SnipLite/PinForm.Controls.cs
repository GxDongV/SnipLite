using System.Drawing.Drawing2D;
using SnipLite.Plugin.Abstractions;
using SnipLite.Plugins;

namespace SnipLite;

internal sealed partial class PinForm
{
    private enum PinControl { None, Edit, Resize }
    private PinControl _hotControl;
    private bool _controlsVisible, _editPressed, _resizing;
    private Rectangle _resizeStart;
    private Point _resizeOrigin;
    private float _resizeScale;
    private PluginImagePreview? _editor;

    private int Px(int value) => (int)Math.Round(value * DeviceDpi / 96f);
    private Rectangle EditBounds
    {
        get
        {
            if (_previewHost == null) return Rectangle.Empty;
            var side = Math.Min(Px(26), Math.Min(ClientSize.Width, ClientSize.Height) - Px(6));
            return side < 15 ? Rectangle.Empty : new Rectangle(Px(3), Px(3), side, side);
        }
    }
    private Rectangle GripBounds
    {
        get
        {
            var side = Math.Min(Px(19), Math.Min(ClientSize.Width, ClientSize.Height) / 2);
            return new Rectangle(ClientSize.Width - side, ClientSize.Height - side, side, side);
        }
    }

    private PinControl ControlAt(Point point) => GripBounds.Contains(point) ? PinControl.Resize
        : EditBounds.Contains(point) ? PinControl.Edit : PinControl.None;

    private void UpdatePinHover(Point point)
    {
        var visible = ClientRectangle.Contains(point) && !_mouseThrough;
        var hot = visible ? ControlAt(point) : PinControl.None;
        if (_controlsVisible != visible || hot != _hotControl)
        {
            _controlsVisible = visible;
            _hotControl = hot;
            Invalidate(EditBounds);
            Invalidate(GripBounds);
            if (_zoomBadgeTimer.Enabled) Invalidate();
        }
        if (hot == PinControl.Resize) Cursor = Cursors.SizeNWSE;
        if (hot == PinControl.Edit) Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (!Capture) UpdatePinHover(PointToClient(Cursor.Position));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_resizing && !_editPressed) UpdatePinHover(new Point(-1, -1));
    }

    private void DrawPinControls(Graphics graphics)
    {
        if (!_controlsVisible && !_resizing) return;
        var scale = DeviceDpi / 96f;
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var theme = AppTheme.Current;
        var edit = EditBounds;
        if (!edit.IsEmpty && !_resizing)
        {
            var hover = _hotControl == PinControl.Edit;
            FluentDrawing.Surface(graphics, edit, scale * 6, hover ? theme.Accent : theme.Card, theme.Border);
            if (_editPressed) edit.Inflate(-2, -2);
            FluentIcons.DrawToolbarIcon(graphics, "pen", edit, Math.Min(scale, edit.Width / 26f), hover ? theme.OnAccent : theme.Text);
        }
        var grip = GripBounds;
        var ink = _resizing || _hotControl == PinControl.Resize ? theme.Accent : Color.White;
        using var edge = new Pen(Color.FromArgb(145, 0, 0, 0), 2.35f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var line = new Pen(ink, 1.2f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float x = grip.Right - 3 * scale, y = grip.Bottom - 3 * scale;
        for (int i = 1; i <= 3; i++)
        {
            var length = i * grip.Width * .22f;
            graphics.DrawLine(edge, x - length, y, x, y - length);
            graphics.DrawLine(line, x - length, y, x, y - length);
        }
        graphics.Restore(state);
    }

    private bool BeginPinControl(Point point)
    {
        if (GetKeyState((int)Keys.Space) < 0) return false;
        UpdatePinHover(point);
        if (_hotControl == PinControl.None) return false;
        _resizing = _hotControl == PinControl.Resize;
        _editPressed = !_resizing;
        _resizeStart = Bounds;
        _resizeOrigin = ImageOrigin;
        _resizeScale = _scale;
        _grab = PointToScreen(point);
        Capture = true;
        Invalidate();
        return true;
    }

    private void ResizePin(Point cursor)
    {
        int dx = cursor.X - _grab.X, dy = cursor.Y - _grab.Y;
        var screen = Screen.FromRectangle(_resizeStart);
        var limit = ViewLimit(screen.WorkingArea);
        // Once one axis fills the desktop the other axis still controls magnification.
        var width = _resizeStart.Width;
        var height = _resizeStart.Height;
        var delta = width == limit.Width && height < limit.Height ? dy / (double)height
            : height == limit.Height && width < limit.Width ? dx / (double)width
            : (dx * (double)width + dy * (double)height) / ((double)width * width + (double)height * height);
        var min = Math.Min(_resizeScale, Math.Min(MinZoom, FitScale(screen.WorkingArea)));
        var scale = Math.Clamp((float)(_resizeScale * (1 + delta)), min, MaxZoom);
        var ratio = scale / _resizeScale;
        var origin = new Point(_resizeStart.X - (int)Math.Round((_resizeStart.X - _resizeOrigin.X) * ratio),
            _resizeStart.Y - (int)Math.Round((_resizeStart.Y - _resizeOrigin.Y) * ratio));
        _thumbnail = false;
        _scale = scale;
        ApplyLayout(screen, origin);
    }

    private void EditPin()
    {
        if (_previewHost == null) return;
        if (_editor is { IsDisposed: false }) { _editor.RestoreAndActivate(); return; }
        var editor = _previewHost.CreatePreview(new PluginImage(_image, Bounds), UiText.T("标注贴图"), ApplyPinEdits);
        _editor = editor;
        editor.Disposed += (_, _) => _editor = null;
        try { editor.Show(this); }
        catch { editor.Dispose(); throw; }
    }

    private void ApplyPinEdits(Bitmap result)
    {
        HistoryEntry? history = null;
        try
        {
            if (_historyEntry != null) history = new HistoryEntry(CaptureHistory.Encode(result)) { Location = _location };
        }
        catch { result.Dispose(); throw; }
        if (history != null && _historyEntry != null)
        {
            var index = History.IndexOf(_historyEntry);
            if (index >= 0) History[index] = history;
            _historyEntry = history;
        }
        _ocrCancellation?.Cancel();
        _ocrCancellation = null;
        _ocrDocument = null;
        _textAnchor = _textEnd = -1;
        _scaledCache?.Dispose();
        _scaledCache = null;
        var old = _image;
        _image = result;
        var cropped = old.Size != result.Size;
        old.Dispose();
        if (cropped)
        {
            // A crop creates a new origin, so discard any pan into the old long image.
            _offset = Point.Empty;
            var screen = CurrentScreen;
            var area = screen.WorkingArea;
            var size = ScaledSize(_scale);
            var origin = new Point(Math.Clamp(_location.X, area.Left, Math.Max(area.Left, area.Right - size.Width)),
                Math.Clamp(_location.Y, area.Top, Math.Max(area.Top, area.Bottom - size.Height)));
            ApplyLayout(screen, origin);
        }
        Invalidate();
        if (_settings.PinAutoOcr) _ = RecognizeText(copyAll: false);
    }
}
