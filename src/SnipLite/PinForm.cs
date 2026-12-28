using System.Drawing.Drawing2D;
using SnipLite.Plugins;
using System.Runtime.InteropServices;

namespace SnipLite;

internal sealed partial class PinForm : Form
{
    private static readonly List<PinForm> Open = new();
    private sealed record HistoryEntry(byte[] Png, string? SourceText = null)
    {
        public Point Location { get; set; }
    }

    private static readonly List<HistoryEntry> History = new();
    private HistoryEntry? _historyEntry;
    internal byte[]? HistoryPng => _historyEntry?.Png;
    private static int _group = 1;
    private Bitmap _image;
    private string? _sourceText;
    private readonly AppSettings _settings;
    private readonly PluginHostServices? _previewHost;
    private Font? _interfaceFont;
    private bool _resourcesReleased;
    private CancellationTokenSource? _ocrCancellation;
    private OcrDocument? _ocrDocument;
    private bool _copyAllAfterOcr;
    private bool _selectingText;
    private Point _textDragStart;
    private int _textAnchor = -1;
    private int _textEnd = -1;
    private Point _location;
    private Size _windowSize;
    private float _scale = 1;
    private const float MinZoom = .1f;
    private const float MaxZoom = 5f;
    private const int MinimumVisiblePixels = 32;
    private readonly System.Windows.Forms.Timer _zoomBadgeTimer = new() { Interval = 1000 };
    private Screen CurrentScreen => Screen.FromRectangle(new Rectangle(_location, _windowSize));
    // The HWND stays bounded. The scaled image can be much taller or wider than the desktop.
    private Size _scaledSize;
    private Point _offset;
    private Bitmap? _scaledCache;
    private Rectangle _cacheArea;
    private Size _cacheScale;
    private bool _cacheSmooth;
    private Point ImageOrigin => new(_location.X - _offset.X, _location.Y - _offset.Y);
    private Size ViewLimit(Rectangle area) => new(Math.Min(_settings.PinMaxSize, area.Width),
        Math.Min(_settings.PinMaxSize, area.Height));
    private float FitScale(Rectangle area)
    {
        var limit = ViewLimit(area);
        return Math.Min(limit.Width / (float)_image.Width, limit.Height / (float)_image.Height);
    }
    private double _opacity;
    private bool _dragging;
    private Point _grab;
    private Point _dragStart;
    private bool _exporting;
    private bool _thumbnail;
    private bool _mouseThrough;
    private bool _suppressContext;
    private int _pinGroup;
    private int _flashTicks;
    private readonly System.Windows.Forms.Timer _flashTimer = new() { Interval = 120 };
    private PinShadowWindow? _shadow;
    private Size _shadowSize;
    private int _shadowColor;
    private int _shadowDpi;
    public Bitmap Image => _image;
    internal static event Action? LastPinClosed;
    public static bool AnyVisible => Open.Any(form => form.Visible);
    public static int OpenCount => Open.Count;
    internal static bool HasMouseThrough => Open.Any(pin => pin._mouseThrough);
    public static int RecoverableCount => History.Count(entry => !Open.Any(pin => pin._historyEntry == entry));

    public PinForm(Bitmap image, Point? screenPoint = null, int opacityPercent = 100, AppSettings? settings = null,
        PluginHostServices? previewHost = null, string? sourceText = null)
    {
        _previewHost = previewHost;
        _sourceText = sourceText;
        _image = image; _settings = settings ?? AppSettings.Load(); _pinGroup = _group;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        TopMost = true; DoubleBuffered = true; BackColor = Color.Black; KeyPreview = true; Text = UiText.T("SnipLite 贴图");
        Font = _interfaceFont = _settings.CreateInterfaceFont(); _opacity = Math.Clamp(opacityPercent, 10, 100) / 100d; Opacity = _opacity;
        var anchor = screenPoint ?? Win32.CursorPosition();
        var area = Screen.FromPoint(anchor).WorkingArea;
        FitSize(area);
        _location = new Point(anchor.X - _windowSize.Width / 2, anchor.Y - _windowSize.Height / 2);
        _location = ClampLocation(_location, area);
        ContextMenuStrip = BuildMenu(); Open.Add(this);
        _flashTimer.Tick += (_, _) => SetFlashPhase(_flashTicks - 1);
        _zoomBadgeTimer.Tick += (_, _) => { _zoomBadgeTimer.Stop(); Invalidate(); };
        VisibleChanged += (_, _) =>
        {
            if (!Visible)
            {
                _shadow?.Hide();
                _scaledCache?.Dispose();
                _scaledCache = null;
                return;
            }
            if (IsHandleCreated) ApplyLayout();
            RecordHistory();
        };
    }
    protected override CreateParams CreateParams
    {
        get
        {
            const int toolWindow = 0x00000080, appWindow = 0x00040000;
            var parameters = base.CreateParams;
            parameters.ExStyle = (parameters.ExStyle & ~appWindow) | toolWindow;
            return parameters;
        }
    }
    protected override bool ShowWithoutActivation => !_settings.ActivateNewPin;
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        // The image and its window are sized in physical pixels, including across monitors.
        e.Cancel = true;
        base.OnDpiChanged(e);
    }
    public static void ApplySettingsToAll()
    {
        foreach (var pin in Open.ToArray())
        {
            pin.ApplyTextPreferences();
            pin._editor?.RefreshInterfaceHints();
            pin.Text = UiText.T("SnipLite 贴图");
            var previousFont = pin._interfaceFont;
            pin.Font = pin._interfaceFont = pin._settings.CreateInterfaceFont();
            previousFont?.Dispose(); pin.ApplyLayout(); pin.Invalidate();
            var previous = pin.ContextMenuStrip; pin.ContextMenuStrip = pin.BuildMenu();
            if (previous is not null) SnipMenu.DisposeAfterClose(previous);
        }
    }
    public static void CloseAll() { foreach (var pin in Open.ToArray()) pin.Close(); }
    public static void CloseAllForExit() { CloseAll(); History.Clear(); }
    public static void HideAll() { foreach (var pin in Open.ToArray()) pin.Hide(); }
    public static void ShowAll()
    {
        foreach (var pin in Open.Where(pin => pin._pinGroup == _group).ToArray()) pin.Show();
        Open.LastOrDefault(pin => pin._pinGroup == _group)?.Activate();
    }
    public static void ToggleAll() { if (Open.Any(pin => pin.Visible)) HideAll(); else ShowAll(); }
    public static void SwitchGroup()
    {
        _group = _group % 3 + 1;
        foreach (var pin in Open.ToArray())
        {
            if (pin._pinGroup == _group) { pin.Show(); if (pin._settings.FlashOnGroupSwitch) pin.Flash(3); }
            else pin.Hide();
        }
        Toast.Show(ToastKind.Pin, Localization.LanguageService.Format("贴图分组 {0}", _group));
    }
    public static void ToggleMouseThroughActive()
    {
        var pin = Open.LastOrDefault(pin => pin.ContainsFocus)
            ?? Open.LastOrDefault(pin => pin.Visible && pin._mouseThrough)
            ?? Open.LastOrDefault(pin => pin.Visible);
        if (pin is null) { Toast.Show(ToastKind.Pin, UiText.T("当前没有贴图")); return; }
        pin.ToggleMouseThrough();
    }
    public static bool RestoreHidden()
    {
        if (Open.Any(pin => !pin.Visible && pin._pinGroup == _group)) { ShowAll(); return true; }
        return false;
    }
    public static bool ActivateExisting()
    {
        var pin = Open.LastOrDefault(pin => pin._pinGroup == _group);
        if (pin is null) return false; ShowAll(); pin.Activate(); return true;
    }
    internal static SessionHistory.State Snapshot(CaptureHistory captures, uint? sequence) =>
        new(captures.Entries.Where(c => c.File == null).ToArray(), History.Select(p => new SessionHistory.Pin(p.Png, p.Location, p.SourceText)).ToArray(),
            _group, sequence);

    internal static void RestoreHistory(SessionHistory.State state, int limit)
    {
        _group = state.Group;
        History.Clear();
        foreach (var pin in state.Pins.Take(limit))
            History.Add(new(pin.Png, pin.SourceText) { Location = pin.Location });
    }

    public static void TrimHistory(int limit)
    {
        if (History.Count > limit) History.RemoveRange(limit, History.Count - limit);
    }

    public static bool RestoreLast(AppSettings settings, PluginHostServices previewHost)
    {
        TrimHistory(settings.PinHistoryLimit);
        var entry = History.FirstOrDefault(item => !Open.Any(pin => pin._historyEntry == item));
        if (entry is null) return false;

        var image = Services.DecodePng(new MemoryStream(entry.Png, writable: false)).Image;
        var pin = new PinForm(image, opacityPercent: settings.PinOpacityPercent, settings: settings,
            previewHost: previewHost, sourceText: entry.SourceText)
        {
            _historyEntry = entry,
            _location = entry.Location
        };
        pin.ShowBesideExisting();
        return true;
    }

    private void RecordHistory()
    {
        if (_historyEntry is not null || _settings.PinHistoryLimit <= 0) return;
        _historyEntry = new HistoryEntry(CaptureHistory.Encode(_image), _sourceText) { Location = _location };
        History.Insert(0, _historyEntry);
        TrimHistory(_settings.PinHistoryLimit);
    }

    internal void ShowBesideExisting()
    {
        var area = CurrentScreen.WorkingArea;
        FitSize(area);
        _location = ClampLocation(_location, area);
        var step = Math.Max(20, (int)Math.Round(24 * DeviceDpi / 96f));
        var occupied = Open.Where(pin => pin != this && pin.Visible)
            .Select(pin => pin._location).ToHashSet();
        var origin = _location;
        for (var i = 1; occupied.Any(point => Math.Abs(point.X - _location.X) < step / 2 &&
             Math.Abs(point.Y - _location.Y) < step / 2) && i <= occupied.Count * 2; i++)
        {
            var offset = ((i + 1) / 2) * step * (i % 2 == 0 ? -1 : 1);
            _location = ClampLocation(new Point(origin.X + offset, origin.Y + offset), area);
        }
        Show();
    }
    public static void ResetAllScale() { foreach (var pin in Open.ToArray()) pin.Reset(); }
    public static void ResetAllOpacity() { foreach (var pin in Open.ToArray()) { pin._opacity = 1; pin.Opacity = 1; } }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ApplyLayout(); }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_settings.ActivateNewPin) Win32.SetForegroundWindow(Handle);
        if (_settings.FlashNewPin && !Capture) Flash(1);
        ApplyTextPreferences();
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        ReleaseResources(); base.OnFormClosed(e);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) ReleaseResources();
        base.Dispose(disposing);
    }
    private void ReleaseResources()
    {
        if (_resourcesReleased) return;
        _resourcesReleased = true;
        _editor?.Close();
        _ocrCancellation?.Cancel(); _ocrCancellation = null;
        _ocrDocument = null;
        Open.Remove(this); _flashTimer.Dispose(); _zoomBadgeTimer.Dispose(); _shadow?.Close(); _shadow?.Dispose();
        _shadow = null;
        if (_historyEntry is not null) _historyEntry.Location = _location;
        _historyEntry = null;
        _sourceText = null;
        var menu = ContextMenuStrip; ContextMenuStrip = null;
        if (menu is not null) SnipMenu.DisposeAfterClose(menu);
        Font = Control.DefaultFont;
        _interfaceFont?.Dispose(); _interfaceFont = null;
        _scaledCache?.Dispose();
        _image.Dispose();
        if (Open.Count == 0) LastPinClosed?.Invoke();
    }
    private bool FlashVisible => _flashTicks % 2 == 1;

    private void Flash(int count)
    {
        _flashTimer.Stop();
        SetFlashPhase(count * 2 - 1);
        _flashTimer.Start();
    }

    private void SetFlashPhase(int remaining)
    {
        _flashTicks = Math.Max(0, remaining);
        if (_flashTicks == 0) _flashTimer.Stop();
        Opacity = _settings.PinTranslucentFlash && FlashVisible ? Math.Min(.65, _opacity) : _opacity;
        Invalidate();
    }

    private void FitSize(Rectangle area)
    {
        _scale = Math.Min(_scale, FitScale(area));
        _scaledSize = _windowSize = ScaledSize(_scale);
        _offset = Point.Empty;
    }

    private Size ScaledSize(float scale) => new(Math.Max(1, (int)Math.Round(_image.Width * scale)),
        Math.Max(1, (int)Math.Round(_image.Height * scale)));

    private Point ClampLocation(Point location, Rectangle area) => new(
        Math.Clamp(location.X, area.Left, area.Right - _windowSize.Width),
        Math.Clamp(location.Y, area.Top, area.Bottom - _windowSize.Height));

    private void ApplyLayout() => ApplyLayout(CurrentScreen, ImageOrigin);

    private void ApplyLayout(Screen screen, Point origin)
    {
        var area = screen.WorkingArea;
        var limit = ViewLimit(area);
        var size = ScaledSize(_scale);
        var window = new Size(Math.Min(size.Width, limit.Width), Math.Min(size.Height, limit.Height));
        // When the image spans both edges, move the pixels under the pointer. At an end,
        // resume moving the window itself, keeping a grip just as with a small pin.
        static (int Location, int Offset) Axis(int start, int length, int view, int workStart, int workLength, int low, int high)
        {
            var grip = Math.Min(MinimumVisiblePixels, view);
            start = Math.Clamp(start, low - length + grip, high - grip);
            var offset = Math.Clamp(workStart + (workLength - view) / 2 - start, 0, length - view);
            return (start + offset, offset);
        }
        var bounds = screen.Bounds;
        var x = Axis(origin.X, size.Width, window.Width, area.Left, area.Width, bounds.Left, bounds.Right);
        var y = Axis(origin.Y, size.Height, window.Height, area.Top, area.Height, bounds.Top, bounds.Bottom);
        var offset = new Point(x.Offset, y.Offset);
        var redraw = _scaledSize != size || _offset != offset || _windowSize != window;
        _scaledSize = size;
        _offset = offset;
        _location = new Point(x.Location, y.Location);
        _windowSize = window;
        var resize = Size != window;
        if (resize || Location != _location)
        {
            var flags = Win32.SWP_NOACTIVATE | (resize ? 0u : Win32.SWP_NOSIZE);
            Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, _location.X, _location.Y, window.Width, window.Height, flags);
        }
        UpdateShadow();
        if (redraw || resize) Invalidate();
    }
    private void UpdateShadow()
    {
        if (_resizing || _editor != null || !_settings.PinShadow || !Visible) { _shadow?.Hide(); return; }
        _shadow ??= new PinShadowWindow();
        if (!_shadow.Visible) _shadow.Show(this);
        var scale = DeviceDpi / 96f;
        var margin = PinShadowWindow.MarginAtScale(scale);
        if (_shadowSize != _windowSize || _shadowColor != _settings.PinShadowColor || _shadowDpi != DeviceDpi)
        {
            _shadow.UpdateShadow(new Rectangle(_location, _windowSize), Color.FromArgb(_settings.PinShadowColor), scale);
            _shadowSize = _windowSize; _shadowColor = _settings.PinShadowColor; _shadowDpi = DeviceDpi;
        }
        else if (_shadow.Left != _location.X - margin || _shadow.Top != _location.Y - margin)
            Win32.SetWindowPos(_shadow.Handle, Win32.HWND_TOPMOST, _location.X - margin, _location.Y - margin,
                0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }
    private void PaintImage(Graphics graphics, Rectangle clip)
    {
        var visible = Rectangle.Intersect(new Rectangle(Point.Empty, _windowSize), clip);
        if (visible.Width <= 0 || visible.Height <= 0) return;
        if (_resizing)
        {
            // Avoid allocating a new high-quality cache at every intermediate edge position.
            graphics.InterpolationMode = _settings.PinSmoothScaling ? InterpolationMode.Bilinear : InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            ZoomImageViewport.DrawVisible(graphics, _image, new Rectangle(-_offset.X, -_offset.Y, _scaledSize.Width, _scaledSize.Height), visible);
            return;
        }
        if (_scaledSize == _image.Size)
        {
            _scaledCache?.Dispose();
            _scaledCache = null;
            ZoomImageViewport.DrawVisible(graphics, _image, new Rectangle(-_offset.X, -_offset.Y, _scaledSize.Width, _scaledSize.Height), visible);
            return;
        }

        // Cache a little beyond the viewport so a pan usually needs only an unscaled blit.
        var view = new Rectangle(_offset, _windowSize);
        if (_scaledCache == null || _cacheScale != _scaledSize || !_cacheArea.Contains(view) || _cacheSmooth != _settings.PinSmoothScaling)
        {
            const int padding = 256;
            var width = Math.Min(_scaledSize.Width, view.Width + padding * 2);
            var height = Math.Min(_scaledSize.Height, view.Height + padding * 2);
            var area = new Rectangle(Math.Clamp(view.X - padding, 0, _scaledSize.Width - width),
                Math.Clamp(view.Y - padding, 0, _scaledSize.Height - height), width, height);
            var surface = ZoomImageViewport.Surface(ref _scaledCache, area.Size);
            using var canvas = Graphics.FromImage(surface);
            canvas.Clear(BackColor);
            canvas.InterpolationMode = _settings.PinSmoothScaling ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
            canvas.PixelOffsetMode = PixelOffsetMode.Half;
            ZoomImageViewport.DrawVisible(canvas, _image, new Rectangle(-area.X, -area.Y, _scaledSize.Width, _scaledSize.Height),
                new Rectangle(Point.Empty, area.Size));
            _cacheScale = _scaledSize;
            _cacheArea = area;
            _cacheSmooth = _settings.PinSmoothScaling;
        }
        var source = visible;
        source.Offset(view.X - _cacheArea.X, view.Y - _cacheArea.Y);
        graphics.DrawImage(_scaledCache!, visible, source, GraphicsUnit.Pixel);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintImage(g, e.ClipRectangle);
        DrawTextSelection(g);
        DrawPinControls(g);
        if (_zoomBadgeTimer.Enabled)
        {
            var label = $"{_scale:P0}";
            var padding = Math.Max(3, DeviceDpi / 24);
            var size = TextRenderer.MeasureText(label, Font);
            var badge = new Rectangle(padding, _controlsVisible ? EditBounds.Bottom + padding : padding, size.Width + padding * 2, size.Height + padding);
            using var background = new SolidBrush(Color.FromArgb(220, 25, 25, 25));
            g.FillRectangle(background, badge);
            TextRenderer.DrawText(g, label, Font, badge, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
        if (FlashVisible)
        { using var border = new Pen(_settings.Accent, Math.Max(2, 2 * DeviceDpi / 96f)); g.DrawRectangle(border, 1, 1, Math.Max(1, _windowSize.Width - 2), Math.Max(1, _windowSize.Height - 2)); }
    }
    private bool Gesture(MouseBinding binding, PointerGesture gesture) => binding.Gesture == gesture && binding.Modifiers == ModifierKeys;
    private bool HandleGesture(PointerGesture gesture)
    {
        if (Gesture(_settings.PinCloseMouse, gesture)) { Close(); return true; }
        if (Gesture(_settings.PinResetMouse, gesture)) { Reset(); return true; }
        if (Gesture(_settings.PinThumbnailMouse, gesture)) { ToggleThumbnail(); return true; }
        if (Gesture(_settings.PinCopyTextMouse, gesture)) { CopyAllText(); return true; }
        return false;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (_flashTimer.Enabled) SetFlashPhase(0);
        if (e.Button == MouseButtons.Left && BeginPinControl(e.Location)) return;
        var gesture = e.Button == MouseButtons.Middle ? PointerGesture.MiddleClick : e.Button == MouseButtons.Right ? PointerGesture.RightClick : e.Clicks >= 2 ? PointerGesture.LeftDoubleClick : PointerGesture.LeftClick;
        if (HandleGesture(gesture)) { _suppressContext = e.Button == MouseButtons.Right; return; }
        if (e.Button != MouseButtons.Left) return;
        if (_textEnd >= 0)
        {
            _textEnd = -1;
            Invalidate();
        }
        BeginPinDrag(e.Location, ModifierKeys);
    }

    private int SelectableTextAt(Point point, Keys modifiers) =>
        _settings.CanSelectPinText(modifiers) && GetKeyState((int)Keys.Space) >= 0 && ClientRectangle.Contains(point)
            ? HitText(point) : -1;

    private void BeginPinDrag(Point point, Keys modifiers)
    {
        _textAnchor = SelectableTextAt(point, modifiers);
        if (_textAnchor >= 0)
        {
            _textDragStart = point;
            _selectingText = true;
            Capture = true;
            return;
        }
        Cursor = Cursors.Default;
        _dragging = true; _grab = Win32.CursorPosition(); _dragStart = _grab; Capture = true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_resizing) { ResizePin(Win32.CursorPosition()); return; }
        if (_editPressed) return;
        if (_selectingText) { ExtendTextSelection(e.Location); return; }
        if (!_dragging)
        {
            UpdatePinHover(e.Location);
            if (_hotControl != PinControl.None) return;
            UpdateTextCursor(e.Location);
            return;
        }
        if (_exporting) return;
        var now = Win32.CursorPosition();
        if (ModifierKeys.HasFlag(Keys.Alt) && Math.Abs(now.X - _dragStart.X) + Math.Abs(now.Y - _dragStart.Y) > 6)
        {
            _exporting = true; _dragging = false; Capture = false;
            try
            {
                var folder = Path.Combine(Path.GetTempPath(), "SnipLite", "drag"); Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".png"); _image.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                var data = new DataObject(DataFormats.FileDrop, new[] { path });
                var effect = DoDragDrop(data, DragDropEffects.Copy);
                if (effect != DragDropEffects.None && !_settings.KeepOriginalOnDrag) Close();
            }
            finally { _exporting = false; }
            return;
        }
        MovePin(now);
    }

    private void MovePin(Point cursor)
    {
        if (_grab == cursor) return;
        var origin = ImageOrigin;
        origin.Offset(cursor.X - _grab.X, cursor.Y - _grab.Y);
        _grab = cursor;
        ApplyLayout(Screen.FromPoint(cursor), origin);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (_resizing || _editPressed)
        {
            var edit = _editPressed && EditBounds.Contains(e.Location);
            _resizing = _editPressed = false;
            Capture = false;
            UpdatePinHover(e.Location);
            UpdateShadow();
            Invalidate();
            if (edit) EditPin();
            return;
        }
        if (_selectingText)
        {
            ExtendTextSelection(e.Location);
            _selectingText = false;
            Capture = false;
            UpdateTextCursor(e.Location);
            return;
        }
        _dragging = false;
        Capture = false;
        UpdateShadow();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture) return;
        var resizing = _resizing;
        _selectingText = _dragging = _resizing = _editPressed = false;
        if (_resourcesReleased) return;
        if (resizing) { UpdateShadow(); Invalidate(); }
        var pointer = PointToClient(Cursor.Position);
        UpdatePinHover(pointer);
        if (_hotControl == PinControl.None) UpdateTextCursor(pointer);
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x007B && _suppressContext) { _suppressContext = false; return; }
        base.WndProc(ref m);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!_resizing) AdjustImage(ModifierKeys, Math.Sign(e.Delta), _settings.PinWheelZoom);
    }
    private void AdjustImage(Keys modifiers, int direction, bool allowZoom)
    {
        if (direction == 0) return;
        if (allowZoom && modifiers == _settings.PinZoomModifiers)
            Zoom(direction > 0 ? 1.1f : 1 / 1.1f);
        else if (modifiers == _settings.PinOpacityModifiers) AdjustOpacity(direction);
    }
    private void AdjustOpacity(int direction) { _opacity = Math.Clamp(_opacity + direction * .1, .1, 1); Opacity = _opacity; }
    private void Zoom(float factor)
    {
        var screen = CurrentScreen;
        var cursor = Win32.CursorPosition();
        var anchor = _settings.PinZoomAtCursor && Bounds.Contains(cursor) ? cursor : WindowCenter;
        var fit = FitScale(screen.WorkingArea);
        var next = Math.Clamp(_scale * factor, Math.Min(MinZoom, fit), MaxZoom);
        if (next < fit && _scale > fit) next = fit;
        SetScale(next, anchor, screen);
        _thumbnail = false;
        _zoomBadgeTimer.Stop();
        _zoomBadgeTimer.Start();
        Invalidate();
    }

    private Point WindowCenter => new(_location.X + _windowSize.Width / 2, _location.Y + _windowSize.Height / 2);

    private void SetScale(float scale, Point anchor, Screen screen)
    {
        var origin = ImageOrigin;
        var size = ScaledSize(scale);
        origin = new Point(anchor.X - (int)Math.Round((anchor.X - origin.X) * (double)size.Width / _scaledSize.Width),
            anchor.Y - (int)Math.Round((anchor.Y - origin.Y) * (double)size.Height / _scaledSize.Height));
        var area = screen.WorkingArea;
        if (scale <= FitScale(area) && scale < _scale)
        {
            origin.X = Math.Clamp(origin.X, area.Left, area.Right - size.Width);
            origin.Y = Math.Clamp(origin.Y, area.Top, area.Bottom - size.Height);
        }
        _scale = scale;
        ApplyLayout(screen, origin);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        RefreshDragCursor(e.KeyCode);
        if (e.KeyCode == Keys.Escape) { Close(); return; }
        if (e.Control && e.KeyCode == Keys.C)
        {
            if (HasTextSelection) CopyText(_ocrDocument!.GetText(_textAnchor, _textEnd));
            else Copy();
            e.SuppressKeyPress = true;
            return;
        }
        if (e.Control && e.KeyCode == Keys.S) { SaveAs(); return; }
        if (e.Control && e.KeyCode == Keys.D0) { Reset(); return; }
        if (e.KeyCode is Keys.Add or Keys.Oemplus or Keys.Subtract or Keys.OemMinus)
        {
            var direction = e.KeyCode is Keys.Add or Keys.Oemplus ? 1 : -1;
            AdjustImage(e.Modifiers, direction, allowZoom: true);
            return;
        }
        base.OnKeyDown(e);
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        RefreshDragCursor(e.KeyCode);
        base.OnKeyUp(e);
    }

    private void RefreshDragCursor(Keys key)
    {
        if (Capture || key is not (Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.Space)) return;
        var pointer = PointToClient(Cursor.Position);
        UpdatePinHover(pointer);
        if (_hotControl == PinControl.None) UpdateTextCursor(pointer);
    }
    private void Reset()
    {
        if (_thumbnail && !_settings.ThumbnailAcceptReset) return;
        _thumbnail = false;
        SetScale(1, WindowCenter, CurrentScreen);
    }
    private void ToggleThumbnail()
    {
        _thumbnail = !_thumbnail;
        var scale = _thumbnail ? Math.Min(_settings.ThumbnailWidth / (float)_image.Width, _settings.ThumbnailHeight / (float)_image.Height) : 1;
        SetScale(scale, WindowCenter, CurrentScreen);
    }
    internal static void RestoreMouseInput()
    {
        foreach (var pin in Open.Where(pin => pin._mouseThrough).ToArray()) pin.SetMouseThrough(false);
        Toast.Show(ToastKind.Pin, UiText.T("贴图鼠标穿透已关闭"));
    }
    private void SetMouseThrough(bool enabled)
    {
        _mouseThrough = enabled;
        var style = GetWindowLongPtr(Handle, -20).ToInt64();
        SetWindowLongPtr(Handle, -20, new IntPtr(_mouseThrough ? style | 0x20 : style & ~0x20));
    }
    private void ToggleMouseThrough()
    {
        SetMouseThrough(!_mouseThrough);
        Toast.Show(ToastKind.Pin, _mouseThrough ? MouseThroughHint() : UiText.T("贴图鼠标穿透已关闭"));
    }
    internal string MouseThroughHint()
    {
        var hint = UiText.T("已开启鼠标穿透，可在托盘菜单恢复鼠标操作。");
        var binding = _settings.RegisteredMouseThroughHotkey;
        if (!_settings.Hints.Pin || !_settings.HotkeysEnabled || binding == Keys.None || binding != _settings.MouseThroughHotkey)
            return hint;
        return $"{hint}\n{UiText.T("鼠标穿透开关")} · {HotkeyDefinitions.Format(binding)}";
    }
    private void Copy()
    {
        try { Services.CopyImage(_image, _settings.PinBitmapClipboard, _settings); Toast.Show(ToastKind.Pin, UiText.T("图像已复制")); }
        catch (Exception ex) { Toast.Error(UiText.T("复制失败：") + ex.Message); }
    }
    private void SaveAs()
    {
        try { Services.SaveImageAs(this, _image, _settings); }
        catch (Exception ex) { Toast.Error(UiText.T("保存失败：") + ex.Message); }
    }
    private bool HasTextSelection => _ocrDocument is not null && _textAnchor >= 0 && _textEnd >= 0;

    private int HitText(Point point, bool nearest = false) => _ocrDocument?.HitTest(new PointF(
        (point.X + _offset.X) * (float)_image.Width / _scaledSize.Width,
        (point.Y + _offset.Y) * (float)_image.Height / _scaledSize.Height), nearest) ?? -1;

    private void UpdateTextCursor(Point point) =>
        Cursor = SelectableTextAt(point, ModifierKeys) >= 0 ? Cursors.IBeam : Cursors.Default;

    private void ExtendTextSelection(Point point)
    {
        if (_textEnd < 0 && point == _textDragStart) return;
        var end = HitText(point, nearest: true);
        if (end == _textEnd) return;
        _textEnd = end;
        Invalidate();
    }

    private void DrawTextSelection(Graphics graphics)
    {
        if (!HasTextSelection) return;
        var first = Math.Min(_textAnchor, _textEnd);
        var last = Math.Max(_textAnchor, _textEnd);
        var sx = _scaledSize.Width / (float)_image.Width;
        var sy = _scaledSize.Height / (float)_image.Height;
        using var fill = new SolidBrush(Color.FromArgb(100, _settings.Accent));
        for (var i = first; i <= last; i++)
        {
            var bounds = _ocrDocument!.Characters[i].Bounds;
            graphics.FillRectangle(fill, bounds.X * sx - _offset.X, bounds.Y * sy - _offset.Y, bounds.Width * sx, bounds.Height * sy);
        }
    }

    internal Action<string> WriteClipboardText = Clipboard.SetText;

    private void CopyAllText()
    {
        if (_resourcesReleased) return;
        if (_sourceText is { } original) CopyText(original);
        else _ = RecognizeText(copyAll: true);
    }

    private void CopyText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) { Toast.Show(ToastKind.Recognition, UiText.T("没有识别到文字")); return; }
        try { WriteClipboardText(text); Toast.Show(ToastKind.Recognition, UiText.T("文字已复制")); }
        catch { Toast.Error(UiText.T("复制失败，请重试")); }
    }

    private bool _autoOcrEnabled;
    private OcrModelKind _pinOcrModel;
    private void ApplyTextPreferences()
    {
        var modelChanged = _pinOcrModel != _settings.OcrModel;
        if (modelChanged || _autoOcrEnabled != _settings.PinAutoOcr)
        {
            _pinOcrModel = _settings.OcrModel;
            _autoOcrEnabled = _settings.PinAutoOcr;
            if (modelChanged || !_autoOcrEnabled)
            {
                if (modelChanged || !_copyAllAfterOcr)
                {
                    _ocrCancellation?.Cancel();
                    _ocrCancellation = null;
                }
                _ocrDocument = null;
                _textAnchor = _textEnd = -1;
                if (_selectingText) { _selectingText = false; Capture = false; }
            }
            if (_autoOcrEnabled || _copyAllAfterOcr) _ = RecognizeText(copyAll: false);
        }
        UpdateTextCursor(PointToClient(Cursor.Position));
    }

    private async Task RecognizeText(bool copyAll)
    {
        if (_resourcesReleased) return;
        if (_ocrDocument is { } cached)
        {
            if (copyAll) CopyText(cached.Text);
            return;
        }
        _copyAllAfterOcr |= copyAll;
        if (_ocrCancellation is not null) return;
        using var cancellation = new CancellationTokenSource();
        _ocrCancellation = cancellation;
        try
        {
            OcrDocument document;
            using (var snapshot = _image.Clone(new Rectangle(Point.Empty, _image.Size), System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                document = await Services.RecognizeTextAsync(snapshot, _settings.OcrModel, cancellation.Token);
            if (_resourcesReleased || IsDisposed || cancellation.IsCancellationRequested) return;
            _ocrDocument = document;
            if (!Capture && _hotControl == PinControl.None) UpdateTextCursor(PointToClient(Cursor.Position));
            if (_copyAllAfterOcr) CopyText(document.Text);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!_resourcesReleased && !IsDisposed && _copyAllAfterOcr) Toast.Error(UiText.T("识别失败：") + ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_ocrCancellation, cancellation))
            {
                _copyAllAfterOcr = false;
                _ocrCancellation = null;
            }
        }
    }
    private async void ScanQr()
    {
        using var snapshot = _image.Clone(new Rectangle(Point.Empty, _image.Size), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var text = await Task.Run(() => Services.DecodeQr(snapshot));
        if (IsDisposed) return;
        if (string.IsNullOrEmpty(text)) { Toast.Show(ToastKind.Recognition, UiText.T("没有检测到二维码 / 条码")); return; }
        using var dialog = new RecognitionResultForm(text, _settings); dialog.ShowDialog(this);
    }
    private ContextMenuStrip BuildMenu()
    {
        var menu = SnipMenu.Create(_settings.CreateInterfaceFont());
        ToolStripMenuItem Item(string text, Action action, string key = "") => SnipMenu.Item(text, action, _settings.Hints.Pin ? key : "");
        if (_previewHost != null) menu.Items.Add(SnipMenu.Item(UiText.T("标注贴图"), EditPin, iconId: "pen"));
        menu.Items.Add(Item("复制图像", Copy, "Ctrl+C"));
        menu.Items.Add(Item("复制全部文字", CopyAllText));
        menu.Items.Add(Item("另存为…", SaveAs, "Ctrl+S"));
        menu.Items.Add(Item("识别二维码", ScanQr));
        menu.Items.Add(new ToolStripSeparator()); menu.Items.Add(Item("原始大小", Reset, "Ctrl+0"));
        menu.Items.Add(Item("快速缩略图", ToggleThumbnail)); menu.Items.Add(Item("鼠标穿透开关", ToggleMouseThrough));
        var groups = SnipMenu.Item("移动到分组");
        for (var i = 1; i <= 3; i++) { var group = i; groups.DropDownItems.Add(Item(Localization.LanguageService.Format("分组 {0}", group), () => { _pinGroup = group; if (_pinGroup != _group) Hide(); })); }
        menu.Items.Add(groups); menu.Items.Add(Item("关闭", Close, "Esc")); menu.Items.Add(Item("关闭全部贴图", CloseAll));
        menu.Items.Add(Item("隐藏 / 显示所有贴图", ToggleAll)); menu.Items.Add(Item("恢复 100% 不透明度", () => { _opacity = 1; Opacity = 1; }));
        UiText.Apply(menu, _settings.DisplayLanguage); return menu;
    }
    [DllImport("user32.dll")] private static extern short GetKeyState(int key);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
}
