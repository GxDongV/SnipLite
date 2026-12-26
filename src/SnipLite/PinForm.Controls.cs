using System.Drawing.Drawing2D;

namespace SnipLite;

internal sealed partial class PinForm
{
    private enum PinControl { None, Edit, Resize }
    private PinControl _hotControl;
    private bool _controlsVisible, _editPressed, _resizing;
    private Rectangle _resizeStart;
    private Point _resizeOrigin;
    private float _resizeScale;
    private CaptureForm? _editor;
    private Point _resizeDirection;

    private int Px(int value) => (int)Math.Round(value * DeviceDpi / 96f);
    private Rectangle EditBounds
    {
        get
        {
            if (_previewHost == null) return Rectangle.Empty;
            var inset = Px(6);
            var side = Math.Min(Px(26), Math.Min(ClientSize.Width, ClientSize.Height) - 2 * inset);
            return side < 15 ? Rectangle.Empty : new Rectangle(inset, inset, side, side);
        }
    }
    // -1 and +1 identify the moving side. Leave the middle available for moving even tiny pins.
    private Point ResizeDirection(Point point)
    {
        if (!ClientRectangle.Contains(point)) return Point.Empty;
        int Axis(int position, int length, int hit)
        {
            var band = Math.Min(hit, length / 3);
            return position < band ? -1 : position >= length - band ? 1 : 0;
        }
        var x = Axis(point.X, ClientSize.Width, Px(6));
        var y = Axis(point.Y, ClientSize.Height, Px(6));
        if (x != 0 || y != 0)
            return new Point(Axis(point.X, ClientSize.Width, Px(12)), Axis(point.Y, ClientSize.Height, Px(12)));
        return Point.Empty;
    }

    private static Cursor EdgeCursor(Point direction) => direction switch
    {
        { X: 0 } => Cursors.SizeNS,
        { Y: 0 } => Cursors.SizeWE,
        _ => direction.X == direction.Y ? Cursors.SizeNWSE : Cursors.SizeNESW
    };

    private void UpdatePinHover(Point point)
    {
        var visible = ClientRectangle.Contains(point) && !_mouseThrough;
        var direction = visible && GetKeyState((int)Keys.Space) >= 0 ? ResizeDirection(point) : Point.Empty;
        var hot = !direction.IsEmpty ? PinControl.Resize :
            visible && EditBounds.Contains(point) ? PinControl.Edit : PinControl.None;
        if (_controlsVisible != visible || hot != _hotControl)
        {
            _controlsVisible = visible;
            _hotControl = hot;
            Invalidate(EditBounds);
            if (_zoomBadgeTimer.Enabled) Invalidate();
        }
        if (hot == PinControl.Resize) Cursor = EdgeCursor(direction);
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
        if (!_controlsVisible || _resizing) return;
        var scale = DeviceDpi / 96f;
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var theme = AppTheme.Current;
        var edit = EditBounds;
        if (!edit.IsEmpty)
        {
            var hover = _hotControl == PinControl.Edit;
            FluentDrawing.Surface(graphics, edit, scale * 6, hover ? theme.Accent : theme.Card, theme.Border);
            if (_editPressed) edit.Inflate(-2, -2);
            FluentIcons.DrawToolbarIcon(graphics, "pen", edit, Math.Min(scale, edit.Width / 26f), hover ? theme.OnAccent : theme.Text);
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
        _resizeDirection = ResizeDirection(point);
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
        var dx = (cursor.X - _grab.X) * _resizeDirection.X;
        var dy = (cursor.Y - _grab.Y) * _resizeDirection.Y;
        var screen = Screen.FromRectangle(_resizeStart);
        var limit = ViewLimit(screen.WorkingArea);
        // Once one axis fills the desktop the other axis still controls magnification.
        var width = _resizeStart.Width;
        var height = _resizeStart.Height;
        var delta = _resizeDirection.Y == 0 ? dx / (double)width
            : _resizeDirection.X == 0 ? dy / (double)height
            : width == limit.Width && height < limit.Height ? dy / (double)height
            : height == limit.Height && width < limit.Width ? dx / (double)width
            : (dx * (double)width + dy * (double)height) / ((double)width * width + (double)height * height);
        var min = Math.Min(_resizeScale, Math.Min(MinZoom, FitScale(screen.WorkingArea)));
        var scale = Math.Clamp((float)(_resizeScale * (1 + delta)), min, MaxZoom);
        // Anchor the opposite corner or the midpoint of the opposite edge, including any pan.
        var initial = ScaledSize(_resizeScale);
        var next = ScaledSize(scale);
        static int Origin(int start, int length, int direction, int image, int before, int after)
        {
            var anchor = start + length * (1 - direction) / 2d;
            return (int)Math.Round(anchor - (anchor - image) * after / before);
        }
        var origin = new Point(
            Origin(_resizeStart.X, width, _resizeDirection.X, _resizeOrigin.X, initial.Width, next.Width),
            Origin(_resizeStart.Y, height, _resizeDirection.Y, _resizeOrigin.Y, initial.Height, next.Height));
        _thumbnail = false;
        _scale = scale;
        ApplyLayout(screen, origin);
    }

    private void EditPin()
    {
        if (_previewHost == null) return;
        if (_editor is { IsDisposed: false }) { _editor.Activate(); return; }
        var area = CurrentScreen.WorkingArea;
        var size = ScaledSize(Math.Min(_scale, FitScale(area)));
        var frame = new Rectangle(
            Math.Clamp(Left + (Width - size.Width) / 2, area.Left, area.Right - size.Width),
            Math.Clamp(Top + (Height - size.Height) / 2, area.Top, area.Bottom - size.Height), size.Width, size.Height);
        CaptureForm editor;
        try
        {
            editor = new CaptureForm(SystemInformation.VirtualScreen, CaptureMode.Snip, _settings, frame,
                showFrozenCursor: false, pinSource: _image);
            editor.BindPinPlugins(_previewHost);
        }
        catch (Exception error) { Program.Report(error); return; }
        _editor = editor;
        // The editor displays the pin until it closes. Don't leave the old window underneath a moved or fitted image.
        Region = new Region(Rectangle.Empty);
        _shadow?.Hide();
        editor.Disposed += (_, _) =>
        {
            _editor = null;
            if (_resourcesReleased || IsDisposed || Disposing) return;
            Region = null;
            UpdateShadow();
            Invalidate();
        };
        editor.OutputRequested += result =>
        {
            try
            {
                if (result.Action == CaptureAction.Pin && !result.CreateNewPin) ApplyPinEdits(result.Image, result.Bounds);
                else _previewHost.PublishPinEdit(result);
                return true;
            }
            catch (Exception error)
            {
                Toast.Error(UiText.T("截图输出失败：") + error.Message);
                return false;
            }
        };
        try { editor.Show(this); }
        catch (Exception error) { editor.Dispose(); Program.Report(error); }
    }

    internal void MoveDuringEdit(Point delta)
    {
        _location.Offset(delta);
        Location = _location;
    }

    private void ApplyPinEdits(Bitmap result, Rectangle bounds)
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
        _copyAllAfterOcr = false;
        _ocrDocument = null;
        _sourceText = null;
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
            var screen = Screen.FromRectangle(bounds);
            var area = screen.WorkingArea;
            var size = ScaledSize(_scale);
            var origin = new Point(Math.Clamp(bounds.X, area.Left, Math.Max(area.Left, area.Right - size.Width)),
                Math.Clamp(bounds.Y, area.Top, Math.Max(area.Top, area.Bottom - size.Height)));
            ApplyLayout(screen, origin);
            if (_historyEntry != null) _historyEntry.Location = _location;
        }
        Invalidate();
        if (_settings.PinAutoOcr) _ = RecognizeText(copyAll: false);
    }
}
