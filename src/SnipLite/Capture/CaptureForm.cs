using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace SnipLite;

internal enum CaptureMode
{
    Snip,
    Ocr,
    QuickOcr,
    Translation,
    Qr,
    PluginRegion,
    QuickCopy
}

/// <summary>
/// Full virtual-screen overlay: freeze the desktop, pick a region, annotate it,
/// then copy / save / pin. All maths are in physical pixels so mixed-DPI
/// setups behave the same everywhere.
/// </summary>
internal sealed partial class CaptureForm : Form
{
    private const int MagnifierSize = 168;
    private const int RegionDragThreshold = 4;
    private const int HoverOutlineDurationMs = 101;
    private const int HoverInitialStepMs = 6;
    private const int HoverGapGraceMs = 48;
    private const int KnownTargetLimit = 128;

    private readonly Rectangle _virtual;
    private readonly Rectangle _initialSizeViewport;
    private readonly Bitmap _screenshot;
    private readonly ShellPanelSnapshot? _shellPanel;
    private bool _activatingOverPanel;
    private CancellationTokenSource? _panelDismissal;
    private readonly SnipCompletion _snipCompletion;
    private readonly bool _ocrCapture;
    private readonly bool _translationCapture;
    private readonly bool _qrCaptureOnly;
    private readonly bool _pluginRegionOnly;
    internal Rectangle? SelectedPluginRegion { get; private set; }
    private readonly AppSettings _settings;
    private readonly Font _badgeFont;
    private readonly Font _magnifierFont;
    private readonly AnnotationBar _bar = new() { AllowDrag = true };
    private readonly List<Shape> _shapes = new();
    private readonly Stack<EditState> _undo = new();
    private readonly Stack<EditState> _redo = new();
    private string? _slider;
    private Bitmap? _annotationLayer;
    private Rectangle _annotationCrop;
    private Rectangle _annotationBounds;
    private bool _annotationDirty = true;
    private Color _drawingColor = AnnotationBar.Palette[3];
    private Color _markerColor = AnnotationBar.Palette[6];
    private bool _hexColor;
    private int _magnifierZoom;
    private readonly DesktopTargets? _targets;
    private readonly NativeUiAutomation? _automation;
    private CancellationTokenSource? _nativePreparation;
    private readonly Task<Rectangle>? _initialAutomationWarmup;
    private Rectangle _hoverTarget;
    private Rectangle _hoverPreviewTarget;
    private IntPtr _hoverPreviewWindow;
    private long _hoverParentReadyAt;
    private bool _hoverHitResolved;
    private readonly record struct HoverOutlineMotion(Rectangle Target, IntPtr Window,
        RectangleF From, long Started, long Ends)
    {
        public bool IsComplete(long timestamp) => From == Target || timestamp >= Ends;

        public RectangleF FrameAt(long timestamp)
        {
            if (IsComplete(timestamp)) return Target;
            var progress = (float)Math.Clamp((timestamp - Started) / (double)(Ends - Started), 0, 1);
            var eased = progress * (2 - progress);
            float At(float origin, float destination) => origin + (destination - origin) * eased;
            return RectangleF.FromLTRB(At(From.Left, Target.Left), At(From.Top, Target.Top),
                At(From.Right, Target.Right), At(From.Bottom, Target.Bottom));
        }
    }

    private HoverOutlineMotion _hoverOutline;
    private RectangleF _hoverOutlineFrame;
    private bool _paintingCaptureFrame;
    private (Rectangle Bounds, string Label, int Padding)? _frameBadge;
    private RectangleF[]? _capturePaintClips;
    private long _hoverPresentedAt;
    private readonly CaptureFrameScheduler _captureFrames;
    private long _nextCaptureFrameAt;
    private long _captureFramePeriod = Stopwatch.Frequency / 60;
    private Screen? _captureDisplay;
    private readonly Dictionary<string, long> _captureDisplayPeriods = new();
    private DesktopTargets.NativeHit _nativeTarget;
    private readonly HashSet<Rectangle> _targetCandidates = new();
    private readonly List<(DesktopTargets.NativeHit Hit, Rectangle Bounds)> _knownTargets = new();
    private Point? _targetCandidatePoint;
    private bool _wheelTargetSelected;
    private Rectangle _targetBeforeFullScreen;
    private int _targetWheelRemainder;
    private int _targetWheelSteps;
    private long _targetWheelTime;
    private readonly HashSet<IntPtr> _accessibleWindows = new();
    private readonly System.Windows.Forms.Timer _targetTimer = new() { Interval = 40 };
    private (Point Point, DesktopTargets.NativeHit Hit)? _lastResolvedTarget;
    private long _lastTargetResolvedAt;
    private long _targetPointChangedAt;
    private bool _automationQueryRunning;
    private (Point Point, DesktopTargets.NativeHit Hit)? _lastResolvedAutomation;
    private long _lastAutomationResolvedAt;
    private readonly Rectangle? _preset;
    internal Size SelectionRatio { get; private set; }
    private readonly Win32.CursorSnapshot? _outputCursor;
    private CaptureKeyboardHook? _keyboardHook;
    private readonly List<ContextMenuStrip> _optionMenus = new();
    private CaptureCrosshair? _crosshair;

    private Shape? _current;
    private readonly StrokeSampler _strokeSampler = new();
    private bool PreviewStroke => !_recordingLive && (StrokeSampler.Supports(_current) || _current is MarkerShape { TextRuns: not null });
    private Point _anchor;
    private Point _cursor;
    private Rectangle _selection;
    private Rectangle _selectionSizeBadge;
    private bool _sizeBadgePressed;
    private bool _sizeEditorOpen;
    private bool _colorPickerOpen;
    private bool _saveDialogOpen;
    private bool _cancelOnRightRelease;
    private enum RegionGesture { Idle, PressedTarget, PressedOutside, Drawing }
    private RegionGesture _regionGesture;
    private bool IsPickingRegion => _regionGesture != RegionGesture.Idle;
    private bool _hasSelection;
    private bool _showMagnifier;
    private bool _finished;
    private bool _resourcesReleased;
    private int _dragMode; // 0 = idle, 1 = new selection / drawing, 2 = move, 3+ = resize anchor
    private Rectangle _dragStartSelection;
    private Point _dragStartCursor;
    private bool _barVisible;
    private readonly UiTransition _mainBarTransition = new();
    private readonly UiTransition _optionsTransition = new();
    private (ToolKind Tool, bool Options, bool Translation) _visibleOptions;
    private float _mainBarProgress = 1;
    private float _optionsProgress = 1;
    private readonly ToolTip _toolTip = new() { InitialDelay = 400, ReshowDelay = 100 };
    private string _hoverHint = "";
    private Rectangle _shortcutHintBounds;
    private MagnifierFrame? _magnifierFrame;
    private Point? _magnifierPresentedPoint;
    private bool _magnifierFramePending;
    private bool MagnifierVisible => _pinSource == null && (_showMagnifier || _dragMode >= 3 || _settings.AutoMagnifier && !_hasSelection);
    private bool DrawingRectangleOrEllipse => _dragMode == 1 && _current is BoxShape;

    public event Func<CaptureResult, bool>? OutputRequested;
    public event Action<string, Rectangle>? PluginRequested;
    internal event Func<string, Task>? ScreenshotPluginRequested;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal IReadOnlySet<string> ScreenshotPluginIds { get; init; } = new HashSet<string>();
    internal Func<bool>? IsCompanionWindowActive;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<(string Id, string Title, Image? Icon)> PluginButtons { get; set; } = Array.Empty<(string, string, Image?)>();

    public CaptureForm(Rectangle virtualScreen, CaptureMode mode, AppSettings settings, Rectangle? preset = null, bool showFrozenCursor = true, Size selectionRatio = default, Bitmap? pinSource = null)
    {
        _virtual = virtualScreen;
        _pinSource = pinSource;
        var initialPointer = Win32.CursorPosition();
        _initialSizeViewport = LocalTarget(Screen.FromPoint(initialPointer).Bounds);
        if (_initialSizeViewport.IsEmpty) _initialSizeViewport = new Rectangle(Point.Empty, _virtual.Size);
        _snipCompletion = mode switch
        {
            CaptureMode.Snip when pinSource == null => settings.AfterSelection,
            CaptureMode.QuickCopy => SnipCompletion.CopyAndExit,
            _ => SnipCompletion.Edit
        };
        _ocrCapture = mode is CaptureMode.Ocr or CaptureMode.QuickOcr;
        _ocrCompletion = mode == CaptureMode.QuickOcr ? OcrCompletion.CopyAndExit : settings.CaptureOcrCompletion;
        _translationCapture = mode == CaptureMode.Translation;
        _qrCaptureOnly = mode == CaptureMode.Qr;
        _pluginRegionOnly = mode == CaptureMode.PluginRegion;
        _settings = settings;
        _hexColor = settings.ColorHex;
        _magnifierZoom = settings.MagnifierZoom;
        _preset = preset;
        SelectionRatio = selectionRatio;
        if (pinSource == null)
        {
            // Plugin pickers return coordinates for a later live capture.
            // Dismissing a shell panel would change the content they receive.
            if (!_pluginRegionOnly)
                _shellPanel = ShellPanelSnapshot.TryCreate(settings.DetectWindows && preset == null,
                    settings.DetectElements && preset == null);
            if (settings.DetectWindows || settings.DetectElements) _targets = new DesktopTargets(_shellPanel);
        }
        if (pinSource == null && settings.DetectElements)
        {
            var automation = _automation = new NativeUiAutomation();
            if (preset is null && _targets!.NativeAt(initialPointer, false) is { Window: var window, WindowBounds: var bounds }
                && window != IntPtr.Zero)
            {
                // Prepare the first UIA path alongside the desktop capture.
                _initialAutomationWarmup = Task.Run(() => automation.Bounds(window, initialPointer, bounds, new HashSet<Rectangle>()));
            }
        }

        var captureCursor = pinSource == null && !_pluginRegionOnly && settings.CaptureCursor && !settings.DisableCursorCapture;
        _screenshot = pinSource == null
            ? ScreenCapture.Capture(_virtual, includeCursor: captureCursor && showFrozenCursor)
            : new Bitmap(preset!.Value.Width, preset.Value.Height, PixelFormat.Format32bppPArgb);
        if (captureCursor && !showFrozenCursor) _outputCursor = Win32.CaptureCursor();

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.Black;
        Cursor = Cursors.Cross;
        KeyPreview = true;
        _ = new StepNumberEditor(this, _bar, () => _selectedAnnotation as StepShape, SaveUndo, InvalidateAnnotations);
        Text = "SnipLite";
        if (pinSource != null) InitializePinFrame(preset!.Value);

        _badgeFont = new Font("Consolas", 10f, FontStyle.Bold);
        // The magnifier includes localized text. Consolas may render CJK glyphs as boxes in GDI.
        _magnifierFont = InterfaceTypography.Default.CreateFont();
        _targetTimer.Tick += (_, _) =>
        {
            if (_finished || !Visible) return;
            if (MagnifierVisible ? Clamp(CursorToLocal()) != _magnifierPresentedPoint : _magnifierFrame is not null)
                QueueMagnifierFrame();
            if (!_hasSelection && !IsPickingRegion) UpdateTarget();
        };
        _captureFrames = new CaptureFrameScheduler(this, PresentCaptureFrame);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ReleaseResources();
        base.Dispose(disposing);
    }

    internal void RefreshInterfaceHints()
    {
        if (IsDisposed || _finished) return;
        _toolTip.Hide(this);
        UpdateShortcutHint();
        UpdateHint();
        QueueMagnifierFrame();
        Invalidate();
    }

    private float Ui => DeviceDpi / 96f;

    private int Zoom => Math.Clamp(_magnifierZoom, 2, 16);

    private int SelectionHandleSize => Math.Max(8, (int)Math.Round(8 * Ui));

    protected override void OnShown(EventArgs e)
    {
        Localization.LanguageService.Changed += RefreshInterfaceHints;

        Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST,
            _virtual.X, _virtual.Y, _virtual.Width, _virtual.Height,
            Win32.SWP_SHOWWINDOW | Win32.SWP_NOACTIVATE);

        _bar.Scale = Ui;
        _bar.Accent = _settings.Accent;
        _bar.Typography = InterfaceTypography.FromSettings(_settings);
        if (_preset is Rectangle preset)
        {
            preset.Offset(-_virtual.X, -_virtual.Y);
            _selection = Rectangle.Intersect(preset, new Rectangle(Point.Empty, _virtual.Size));
            _hasSelection = _selection.Width > 0 && _selection.Height > 0;
        }
        if (_pinSource == null && (_settings.BlockLeftWindows || _settings.BlockRightWindows || _settings.IgnoreInjectedCopy))
            _keyboardHook = new CaptureKeyboardHook(Handle, _settings);

        Activate();
        if (_shellPanel != null) _ = ActivateOverPanelAsync(_shellPanel);
        _cursor = CursorToLocal();
        if (_pinSource == null && _settings.ShowCrosshair) _crosshair = new CaptureCrosshair(this, _virtual, _settings.Accent);
        UpdateCursor();
        if (!_hasSelection)
        {
            if (_settings.DetectElements && _targets is { } targets)
            {
                _nativePreparation = new CancellationTokenSource();
                var token = _nativePreparation.Token;
                var pointer = new Point(_cursor.X + _virtual.X, _cursor.Y + _virtual.Y);
                _ = Task.Run(() => targets.PrepareChildren(pointer, token), token);
            }
            UpdateTarget();
            if (_initialAutomationWarmup is { IsCompleted: false } warmup) _ = UpdateTargetAfterWarmup(warmup);
        }
        if (_pinSource == null) _targetTimer.Start();
        QueueMagnifierFrame();
        Invalidate();
        base.OnShown(e);
    }

    private async Task ActivateOverPanelAsync(ShellPanelSnapshot panel)
    {
        bool CanActivate() => !_finished && !IsDisposed && Visible && !IsPickingRegion && !_cancelOnRightRelease
            && (!_hasSelection || _preset != null) && !_sizeEditorOpen && !_colorPickerOpen && !_saveDialogOpen;

        await Task.Yield();
        await panel.PrepareAsync();
        if (!CanActivate()) return;
        UpdateTarget();
        if (panel.StillForeground && CanActivate())
        {
            _activatingOverPanel = true;
            try
            {
                using var timeout = _panelDismissal = new CancellationTokenSource(200);
                try { await panel.ActivateAsync(Handle, timeout.Token); }
                catch (OperationCanceledException) when (timeout.IsCancellationRequested) { }
                finally { _panelDismissal = null; }
                // Windows may briefly report our HWND midway through closing a
                // flyout, then reactivate its previous owner on the next frame.
                var stable = 0;
                for (var attempt = 0; attempt < 10; attempt++)
                {
                    await Task.Delay(40);
                    if (!CanActivate()) return;
                    var foreground = Win32.GetForegroundWindow();
                    if (foreground == Handle)
                    {
                        if (++stable == 2) break;
                        continue;
                    }
                    stable = 0;
                    if (foreground == 0 || panel.StillForeground) continue;
                    if (!ContainsFocus && Control.FromHandle(foreground) is not Form) break;
                    if (Win32.SetForegroundWindow(Handle)) break;
                }
            }
            finally
            {
                _activatingOverPanel = false;
                if (CanActivate() && !ContainsFocus) CheckDeactivation();
            }
        }
        if (CanActivate()) UpdateCursor();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        ReleaseResources();
        base.OnFormClosed(e);
    }

    private void ReleaseResources()
    {
        if (_resourcesReleased) return;
        _resourcesReleased = true;
        _panelDismissal?.Cancel();
        _finished = true;
        Localization.LanguageService.Changed -= RefreshInterfaceHints;
        _recognitionVersion++;
        CancelRecognition();
        _bar.TextMarker.Clear();
        _translation?.Close();
        _targetTimer.Stop(); _targetTimer.Dispose();
        _captureFrames.Dispose();
        _nativePreparation?.Cancel();
        _nativePreparation?.Dispose();
        _automation?.Dispose();
        _mainBarTransition.Dispose();
        _optionsTransition.Dispose();
        _crosshair?.Dispose(); _crosshair = null;
        _keyboardHook?.Dispose();
        _toolTip.Dispose();
        var menus = _optionMenus.ToArray(); _optionMenus.Clear();
        // ToolStrip's modal filter is still unwinding during Closed / owner
        // closure. Release menus on the next UI turn, never inside Closed.
        foreach (var menu in menus) SnipMenu.DisposeAfterClose(menu);

        _caretTimer?.Stop();
        _caretTimer?.Dispose();
        _caretTimer = null;
        _textFont?.Dispose();
        _textFont = null;

        _recordingLive = false;
        _liveEditorTimer?.Dispose();
        _liveEditorTimer = null;
        ReleaseLiveSource();
        _outputCursor?.Dispose();
        if (_pinSource != null && ContextMenuStrip is { } pinMenu)
        {
            ContextMenuStrip = null;
            SnipMenu.DisposeAfterClose(pinMenu);
        }
        _screenshot.Dispose();
        _annotationLayer?.Dispose();
        _badgeFont.Dispose();
        _magnifierFont.Dispose();
        Cursor = Cursors.Cross;
        _textCursor?.Dispose(); _textCursor = null;
    }

    // ---------------------------------------------------------------- paint

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // The frozen screenshot supplies every pixel of a non-live paint.
        if (_recordingLive) base.OnPaintBackground(e);
    }

    protected override void WndProc(ref Message m)
    {
        const int paintMessage = 0x000f;
        const int complexRegion = 3;
        if (m.Msg != paintMessage || !_paintingCaptureFrame)
        {
            base.WndProc(ref m);
            return;
        }

        // WinForms exposes the bounding clip to buffered paints. Retain the
        // native update region so disjoint pieces do not blit the gap between them.
        var update = CreateRectRgn(0, 0, 0, 0);
        try
        {
            if (update != IntPtr.Zero && GetUpdateRgn(m.HWnd, update, false) == complexRegion)
            {
                using var region = Region.FromHrgn(update);
                using var identity = new Matrix();
                _capturePaintClips = region.GetRegionScans(identity);
            }
            base.WndProc(ref m);
        }
        finally
        {
            _capturePaintClips = null;
            if (update != IntPtr.Zero) DeleteObject(update);
        }
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern int GetUpdateRgn(IntPtr window, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool erase);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var dirty = Rectangle.Intersect(e.ClipRectangle, new Rectangle(Point.Empty, _virtual.Size));
        if (dirty.Width <= 0 || dirty.Height <= 0) return;
        if (_pinSource != null)
        {
            using var background = new SolidBrush(AppTheme.Current.Card);
            g.FillRectangle(background, dirty);
            g.DrawImageUnscaled(_screenshot, _pinFrame.Location);
        }
        else if (_recordingLive) DrawPluginFrame(g, e.ClipRectangle);
        else
        {
            var state = g.Save();
            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (_capturePaintClips is { Length: > 1 and <= 32 } clips)
            {
                foreach (var clip in clips)
                {
                    var tile = Rectangle.Intersect(Rectangle.Round(clip), dirty);
                    if (!tile.IsEmpty) g.DrawImage(_screenshot, tile, tile, GraphicsUnit.Pixel);
                }
                using var paintRegion = new Region(Rectangle.Empty);
                foreach (var clip in clips) paintRegion.Union(clip);
                g.Restore(state);
                g.SetClip(paintRegion, CombineMode.Intersect);
            }
            else
            {
                g.DrawImage(_screenshot, dirty, dirty, GraphicsUnit.Pixel);
                g.Restore(state);
            }
        }

        var opening = VisibleRegion;
        if (_pinSource == null && !_recordingLive) using (var dim = new SolidBrush(Color.FromArgb(Math.Clamp(_settings.MaskOpacity, 0, 200), Color.FromArgb(_settings.CaptureMaskColor))))
        {
            if (!opening.IsEmpty)
            {
                // four bands instead of a Region: same pixels, a fraction of the cost
                var s = opening;

                FillDim(Rectangle.FromLTRB(0, 0, _virtual.Width, s.Top));
                FillDim(Rectangle.FromLTRB(0, s.Bottom, _virtual.Width, _virtual.Height));
                FillDim(Rectangle.FromLTRB(0, s.Top, s.Left, s.Bottom));
                FillDim(Rectangle.FromLTRB(s.Right, s.Top, _virtual.Width, s.Bottom));

                void FillDim(Rectangle band)
                {
                    var affected = Rectangle.Intersect(dirty, band);
                    if (affected.Width > 0 && affected.Height > 0) g.FillRectangle(dim, affected);
                }
            }
            else
            {
                g.FillRectangle(dim, dirty);
            }
        }

        if (HasVisibleSelection)
        {
            var state = g.Save();
            g.SetClip(_selection, CombineMode.Intersect);

            if (_hasSelection)
            {
                DrawTranslationOverlay(g, Point.Empty, display: true);
                if (_shapes.Count > 0 || _current is not null && !PreviewStroke)
                    DrawCaptureAnnotations(g, Crop, Crop.Location, dirty);
                if (PreviewStroke)
                {
                    // Repaint the transient stroke over the cached, committed annotations.
                    var strokeState = g.Save();
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    _current!.Render(g, _screenshot);
                    g.Restore(strokeState);
                }
                else if (_shapes.Count == 0 && _current is null && (_annotationLayer is not null || _recordingLive))
                {
                    // Undoing the final mark can leave an entire 4K layer behind.
                    // The recording worker also reads this layer under _liveGate.
                    lock (_liveGate)
                    {
                        _liveHasAnnotations = false;
                        _annotationLayer?.Dispose();
                        _annotationLayer = null;
                    }
                }
                DrawTextPreview(g);
                DrawOcrSelection(g);
            }

            g.Restore(state);

            DrawSelection(g, !_recordingLive && _settings.CaptureAnchors && _hasSelection && !_ocrMode && !_recognitionBusy);
            DrawAnnotationSelection(g);

            if (_hasSelection && (!(_recordingLive || PreviewStroke) || !_selection.Contains(dirty) || _bar.Bounds.IntersectsWith(dirty)))
            {
                _bar.CanUndo = CanRestore(_undo);
                _bar.CanRedo = CanRestore(_redo);
                _bar.EnterAction = _translationCapture || _ocrCapture || _qrCaptureOnly || _ocrMode || _recognitionBusy
                    ? CaptureAction.None : _pinSource != null ? CaptureAction.Pin : _settings.ToolbarEnterAction;
                if (_toolbarDrag is not { Started: true }) LayoutCaptureToolbar();
                UpdateToolbarTransition(_bar.Visible);
                if (_barVisible)
                {
                    _bar.Render(g, _mainBarProgress, _optionsProgress);
                    if (_focusedToolbarItem is { } focused)
                    {
                        var focus = _bar.ItemBounds(focused);
                        if (focus.IsEmpty || !ToolbarItemEnabled(focused)) _focusedToolbarItem = null;
                        else ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(focus, -1, -1),
                            AppTheme.Current.Text, AppTheme.Current.Card);
                    }
                }
                else _focusedToolbarItem = null;
            }
            else if (!_hasSelection)
            {
                UpdateToolbarTransition(false);
            }
        }
        else
        {
            UpdateToolbarTransition(false);

            if (ShowSelectionGuides && _crosshair is null)
            {
                using var cross = new Pen(Color.FromArgb(190, _settings.Accent), 1f);
                g.DrawLine(cross, _cursor.X, 0, _cursor.X, _virtual.Height);
                g.DrawLine(cross, 0, _cursor.Y, _virtual.Width, _cursor.Y);
            }
            if (!opening.IsEmpty)
                DrawRegionOutline(g, opening);
            if (!_shortcutHintBounds.IsEmpty && dirty.IntersectsWith(_shortcutHintBounds))
            {
                var hint = UiText.T("拖动框选 / 单击窗口 · 右键取消 · Alt 放大镜");
                FluentDrawing.Surface(g, _shortcutHintBounds, 6 * Ui, AppTheme.Current.Card);
                TextRenderer.DrawText(g, hint, Font, _shortcutHintBounds, AppTheme.Current.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }

        if (MagnifierVisible && _magnifierFrame is { } magnifier
            && dirty.IntersectsWith(magnifier.Bounds) && g.IsVisible(magnifier.Bounds))
            DrawMagnifier(g, magnifier);

        DrawSelectionBadge(g);
        if (_pinSource != null) UpdatePinRegion();
        if (_hasSelection) _bar.SizePreview.Draw(g, this, _bar, _selection, Ui);
    }

    private void UpdateToolbarTransition(bool visible)
    {
        var wasVisible = _barVisible;
        _barVisible = visible;
        if (!visible)
        {
            if (!wasVisible) return;
            _mainBarTransition.Stop();
            _optionsTransition.Stop();
            _visibleOptions = default;
            _bar.PressedItem = _bar.HoveredItem = null;
            return;
        }
        if (!wasVisible) _mainBarTransition.Start(150, progress =>
        {
            _mainBarProgress = progress;
            Invalidate(_bar.MainBounds);
        });
        var options = (_bar.Tool, _bar.OptionsBounds.Height > 0, TranslationVisible);
        if (options == _visibleOptions) return;
        _visibleOptions = options;
        _optionsTransition.Start(options.Item2 || options.Item3 ? 150 : 0, progress =>
        {
            _optionsProgress = progress;
            if (_bar.OptionsBounds.Height > 0) Invalidate(_bar.OptionsBounds);
            if (TranslationVisible) _translationPanel!.SetRevealProgress(progress);
        });
    }

    private void UpdateToolbarPointer(string? hovered, string? pressed)
    {
        if (_bar.HoveredItem == hovered && _bar.PressedItem == pressed) return;
        foreach (var id in new[] { _bar.HoveredItem, _bar.PressedItem, hovered, pressed }.Distinct())
            if (id is not null && !_bar.ItemBounds(id).IsEmpty) Invalidate(_bar.ItemBounds(id));
        _bar.HoveredItem = hovered;
        _bar.PressedItem = pressed;
    }

    private void DrawRegionOutline(Graphics g, Rectangle bounds)
    {
        // Draw the frame one pixel outside the crop so it can never end up in
        // the captured bitmap (it used to look like a captured guide line).
        using var pen = new Pen(_settings.Accent, _settings.CaptureBorderWidth);
        g.DrawRectangle(pen, bounds.X - 1, bounds.Y - 1, bounds.Width + 1, bounds.Height + 1);
    }

    private Rectangle SelectionHandleBounds(Point anchor)
    {
        var size = SelectionHandleSize;
        return new Rectangle(
            Math.Clamp(anchor.X - size / 2, 2, Math.Max(2, _virtual.Width - size - 2)),
            Math.Clamp(anchor.Y - size / 2, 2, Math.Max(2, _virtual.Height - size - 2)),
            size, size);
    }

    private void DrawSelection(Graphics g, bool handles)
    {
        var r = _selection;
        DrawRegionOutline(g, r);

        if (handles)
        {
            using var brush = new SolidBrush(Color.FromArgb(_settings.CaptureAnchorColor | unchecked((int)0xFF000000)));
            if (_pinSource != null)
            {
                // Keep the entire border inside the square included in the pin's window region.
                using var border = new SolidBrush(_settings.Accent);
                foreach (var anchor in Anchors(r))
                {
                    var bounds = SelectionHandleBounds(anchor);
                    g.FillRectangle(border, bounds);
                    g.FillRectangle(brush, Rectangle.Inflate(bounds, -1, -1));
                }
                return;
            }

            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var halo = new Pen(Color.FromArgb(150, Color.Black), Math.Max(3, 3 * Ui));
            using var edge = new Pen(_settings.Accent, Math.Max(1, 1.5f * Ui));
            foreach (var p in Anchors(r))
            {
                var bounds = SelectionHandleBounds(p);
                g.DrawRectangle(halo, bounds);
                g.FillRectangle(brush, bounds);
                g.DrawRectangle(edge, bounds);
            }
            g.Restore(state);
        }
    }

    private bool HasVisibleSelection => _regionGesture != RegionGesture.PressedTarget && _selection.Width > 0 && _selection.Height > 0;
    private Rectangle VisibleRegion => HasVisibleSelection ? _selection : Rectangle.Round(_hoverOutlineFrame);
    private bool CanPreviewTarget => !_hasSelection && !IsPickingRegion && !_sizeBadgePressed && !_sizeEditorOpen;

    private (Rectangle Bounds, string Label, int Padding) LayoutSelectionBadge(Graphics g)
    {
        var r = VisibleRegion;
        var dimensions = r.IsEmpty ? CaptureRegionForm.DefaultRegionSize(_initialSizeViewport.Size) : r.Size;
        if (_settings.HideOnePixelHint && dimensions.Width <= 1 && dimensions.Height <= 1)
            return (Rectangle.Empty, "", 0);

        if (_pinSource != null && !r.IsEmpty) dimensions = SourceCrop(r).Size;
        var label = $"{dimensions.Width} × {dimensions.Height}";
        var size = g.MeasureString(label, _badgeFont);
        var padding = (int)Math.Ceiling(6 * Ui);
        var badgeSize = new Size((int)Math.Ceiling(size.Width) + padding * 2, (int)Math.Ceiling(size.Height) + padding);
        var gap = (int)Math.Ceiling(10 * Ui);
        if (r.IsEmpty)
            return (new Rectangle(_initialSizeViewport.Left + gap, _initialSizeViewport.Top + gap, badgeSize.Width, badgeSize.Height), label, padding);

        var screenSelection = r; screenSelection.Offset(_virtual.Location);
        var viewport = Screen.FromRectangle(screenSelection).Bounds;
        viewport.Offset(-_virtual.X, -_virtual.Y);
        viewport = Rectangle.Intersect(viewport, new Rectangle(Point.Empty, _virtual.Size));
        var obstacle = _barVisible ? _bar.Bounds : Rectangle.Empty;
        if (TranslationVisible) obstacle = Rectangle.Union(obstacle, _translationPanel!.Bounds);
        return (SelectionBadgeBounds(r, badgeSize, viewport, obstacle, gap), label, padding);
    }

    private void DrawSelectionBadge(Graphics g)
    {
        var (box, label, padding) = _frameBadge ?? LayoutSelectionBadge(g);
        if (_bar.ManualLocation.HasValue && _selectionSizeBadge != box && !IsPickingRegion)
        {
            Invalidate(BadgePaintBounds(_selectionSizeBadge));
            Invalidate(BadgePaintBounds(box));
        }
        _selectionSizeBadge = IsPickingRegion ? Rectangle.Empty : box;
        if (box.IsEmpty) return;

        using var text = new SolidBrush(AppTheme.Current.Text);
        var border = SelectionSizeHit(_cursor) ? _settings.Accent : AppTheme.Current.Border;
        FluentDrawing.Surface(g, box, 6 * Ui, AppTheme.Current.Card, border);
        g.DrawString(label, _badgeFont, text, box.X + padding, box.Y + padding / 2);
    }

    // GDI+ antialiasing can paint one pixel beyond the badge's hit rectangle.
    private static Rectangle BadgePaintBounds(Rectangle box) =>
        box.IsEmpty ? Rectangle.Empty : Rectangle.Inflate(box, 1, 1);

    internal static Rectangle SelectionBadgeBounds(Rectangle selection, Size size, Rectangle viewport, Rectangle obstacle, int gap)
    {
        size = new Size(Math.Min(size.Width, viewport.Width), Math.Min(size.Height, viewport.Height));
        Rectangle Place(int x, int y) => new(Math.Clamp(x, viewport.Left, viewport.Right - size.Width),
            Math.Clamp(y, viewport.Top, viewport.Bottom - size.Height), size.Width, size.Height);
        // Keep the label clear of the selection, handles and toolbar even at a screen edge.
        var above = selection.Top - size.Height - gap;
        var below = selection.Bottom + gap;
        var right = selection.Right + gap;
        var left = selection.Left - size.Width - gap;
        var protectedArea = Rectangle.Inflate(selection, gap, gap);
        ReadOnlySpan<Point> candidates =
        [
            new(selection.Left, above), new(right, selection.Top), new(left, selection.Top),
            new(selection.Left, below), new(selection.Left, obstacle.Bottom + gap),
            new(selection.Left, obstacle.Top - size.Height - gap),
            new(right, below), new(left, below), new(right, above), new(left, above)
        ];
        foreach (var point in candidates)
        {
            var box = Place(point.X, point.Y);
            if (!box.IntersectsWith(protectedArea) && !box.IntersectsWith(obstacle)) return box;
        }
        // Full-screen selections have no outside space. Keep size editing accessible.
        var inside = Place(selection.Left + gap, selection.Top + gap);
        return inside.IntersectsWith(obstacle) ? Place(selection.Left + gap, obstacle.Bottom + gap) : inside;
    }

    private void DrawMagnifier(Graphics g, MagnifierFrame magnifier)
    {
        var (source, box, cell, label, info, sample) = magnifier;
        var zoom = cell.Width;
        var radius = 12 * Ui;
        var lensState = g.Save();
        using var lens = FluentDrawing.Rounded(box, radius);
        g.SetClip(lens, CombineMode.Intersect);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        var palette = AppTheme.Current;
        using (var background = new SolidBrush(palette.Card)) g.FillRectangle(background, box);
        g.DrawImage(_screenshot, box, source, GraphicsUnit.Pixel);
        var visible = VisibleRegion;
        if (visible.Width > 0 && visible.Height > 0)
        {
            var state = g.Save();
            // Keep the underlying sample visible even where the selection guides overlap it.
            g.ExcludeClip(cell);
            g.TranslateTransform(box.X - source.X * zoom, box.Y - source.Y * zoom);
            g.ScaleTransform(zoom, zoom);
            if (_settings.MagnifierMask)
            {
                using var region = new Region(source);
                region.Exclude(visible);
                using var dim = new SolidBrush(Color.FromArgb(_settings.MaskOpacity, Color.FromArgb(_settings.CaptureMaskColor)));
                g.FillRegion(dim, region);
            }
            if (_settings.MagnifierBorder)
            {
                using var selectionPen = new Pen(_settings.Accent, (float)_settings.CaptureBorderWidth / zoom);
                g.DrawRectangle(selectionPen, visible);
            }
            if (_settings.MagnifierAnchors)
            {
                using var anchor = new SolidBrush(Color.FromArgb(255, Color.FromArgb(_settings.CaptureAnchorColor)));
                using var edge = new Pen(_settings.Accent, 1f / zoom);
                foreach (var p in Anchors(visible))
                {
                    g.FillRectangle(anchor, p.X - 1, p.Y - 1, 2, 2);
                    g.DrawRectangle(edge, p.X - 1, p.Y - 1, 2, 2);
                }
            }
            g.Restore(state);
        }

        if (_settings.ShowMagnifierReticle) MagnifierReticle.Draw(g, box, cell, _settings.Accent);
        g.Restore(lensState);
        FluentDrawing.Surface(g, box, radius, null, palette.Border);
        FluentDrawing.Surface(g, label, 8 * Ui, palette.Card, palette.Border);
        var pad = MagnifierPad;
        var swatch = new Rectangle(label.X + pad, label.Y + pad, pad * 2, pad * 2);
        FluentDrawing.Surface(g, swatch, 3 * Ui, sample, palette.Border);
        var textBounds = Rectangle.FromLTRB(swatch.Right + pad, label.Top + pad, label.Right - pad, label.Bottom - pad);
        TextRenderer.DrawText(g, info, _magnifierFont, textBounds, palette.Text, MagnifierTextFlags);
    }

    private static IEnumerable<Point> Anchors(Rectangle r) => AnnotationGeometry.Anchors(r);

    // ---------------------------------------------------------------- input

    private string? ToolbarHitTest(Point point) => _barVisible ? _bar.HitTest(point) : null;
    private bool ToolbarContains(Point point) => _barVisible && (_bar.MainBounds.Contains(point)
        || _bar.OptionsBounds.Contains(point) || _bar.MessageBounds.Contains(point));
    private bool SelectionSizeHit(Point point) => !_finished && !_sizeEditorOpen && !IsPickingRegion
        && _dragMode == 0 && !_recognitionBusy && _selectionSizeBadge.Contains(point);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _panelDismissal?.Cancel();
        _bar.NumberEditor?.Finish();
        FocusToolbarItem(null);
        if (e.Button == MouseButtons.Right)
        {
            if (_pinSource != null) return;
            // Keep the overlay under the pointer until Windows has delivered the release.
            // Closing on button-down sends the matching button-up to the application below.
            Capture = true;
            _cancelOnRightRelease = true;
            return;
        }
        if (e.Button == MouseButtons.Middle && _hasSelection) { ExecuteAction(_settings.MiddleClickAction, _settings.MiddleClickExit); return; }
        if (e.Button != MouseButtons.Left || IsPickingRegion) return;

        var p = Clamp(e.Location);
        _cursor = p;
        if (BeginToolbarDrag(p)) return;
        var toolbarItem = ToolbarHitTest(p);
        if (toolbarItem is not null) UpdateToolbarPointer(toolbarItem, toolbarItem);

        if (_pluginPanel is null && SelectionSizeHit(p))
        {
            _sizeBadgePressed = true;
            Capture = true;
            return;
        }

        if (_ocrMode || _recognitionBusy)
        {
            var command = ToolbarHitTest(p);
            if (command is not null) { ExecuteToolbarItem(command); return; }
            if (_recognitionBusy) return;
            if (ToolbarContains(p)) return;
            _ocrAnchor = _ocrDocument?.HitTest(new PointF(p.X - _ocrCrop.X, p.Y - _ocrCrop.Y), tolerance: 16 * Ui) ?? -1;
            _ocrEnd = _ocrAnchor;
            _bar.ResultCopied = false;
            _selectingText = _ocrAnchor >= 0;
            Capture = _selectingText;
            Invalidate();
            return;
        }

        if (_hasSelection)
        {
            var id = ToolbarHitTest(p);
            if (id != null)
            {
                ExecuteToolbarItem(id);
                return;
            }
            if (ToolbarContains(p)) return;

            ClearQrResult();
            var index = HitAnchor(p);
            if (index >= 0)
            {
                CommitText();
                _dragMode = index + 3;
                UpdateCrosshair();
                _dragStartSelection = _selection;
                _dragStartCursor = p;
                Capture = true;
                QueueMagnifierFrame();
                return;
            }
            var cloneAnnotation = (ModifierKeys & Keys.Control) != 0;
            if (_bar.Tool == ToolKind.Text && !cloneAnnotation && BeginTextAnnotationDrag(p)) return;
            if (_ime is not null && _textPreviewBounds.Contains(p) && !cloneAnnotation)
            {
                var extend = (ModifierKeys & Keys.Shift) != 0;
                var previousAnchor = _ime.SelectionStart;
                PlaceTextCaret(p, extend);
                _editorSelectionAnchor = extend ? previousAnchor : _ime.SelectionStart;
                _selectingEditorText = true; Capture = true;
                return;
            }
            CommitText();
            if (BeginAnnotationDrag(p, cloneAnnotation)) return;
            var text = HitText(p);
            if (text is not null && (_bar.Tool == ToolKind.Text || ReferenceEquals(text, _activeText)))
            {
                EditText(text, p);
                _editorSelectionAnchor = _ime!.SelectionStart;
                _selectingEditorText = true; Capture = true;
                return;
            }

            if (_bar.Tool != ToolKind.None && _selection.Contains(p))
            {
                if (_bar.Tool == ToolKind.Text)
                {
                    BeginText(p);
                    return;
                }

                _activeText = null;
                _anchor = p;
                if (_bar.MarkingText)
                {
                    var draft = _bar.TextMarker.Begin(p, 4 * Ui, _bar);
                    if (draft is null) return;
                    _current = draft;
                    Cursor = Cursors.IBeam;
                    InvalidateMarker(draft.TextBounds);
                }
                else _current = _bar.StartShape(p, Ui);
                _dragMode = 1;
                if (StrokeSampler.Supports(_current)) _strokeSampler.Begin(PointToScreen(e.Location));
                Capture = true;
                if (!PreviewStroke) InvalidateAnnotations();
                else if (_current is MarkerShape { Mode: MarkerMode.Brush } marker)
                {
                    var radius = (int)Math.Ceiling(marker.Width / 2) + 2;
                    Invalidate(Rectangle.Inflate(new Rectangle(p, new Size(1, 1)), radius, radius));
                }
                return;
            }

            if (_pluginPanel is not null) return;
            if (_selection.Contains(p))
            {
                _dragMode = 2;
                if (_pinSource != null)
                {
                    _pinDragStart = _pinFrame;
                    _pinToolbarStart = _bar.MainBounds.Location;
                }
                _dragStartSelection = _selection;
                _dragStartCursor = p;
                Capture = true;
                return;
            }
        }

        if (_pluginPanel is not null || _pinSource != null) return;
        _anchor = p;
        _dragStartSelection = _selection;
        if (_hasSelection)
        {
            _regionGesture = RegionGesture.PressedOutside;
            Capture = true;
            return;
        }
        // Mouse-down can arrive before the next move/timer message. Resolve the
        // native target at the actual click instead of accepting an old highlight.
        UpdateTarget();
        _selection = _hoverTarget.Contains(p) ? _hoverTarget : Rectangle.Empty;
        _regionGesture = _selection.IsEmpty ? RegionGesture.Drawing : RegionGesture.PressedTarget;
        if (_regionGesture == RegionGesture.Drawing) ResetHoverPreview();
        else ResetCaptureFrameSchedule();
        _nativeTarget = default;
        _hoverTarget = Rectangle.Empty;
        ResetTargetWheel();
        UpdateCrosshair();
        Capture = true;
        Invalidate();
    }

    private void UpdateRegionGesture(Point point)
    {
        if (!_dragStartSelection.IsEmpty)
        {
            // Keep the existing document until the replacement is committed on mouse-up.
            var candidate = Normalize(_anchor, point);
            _hasSelection = candidate.Width < 3 || candidate.Height < 3
                || Math.Max(candidate.Width, candidate.Height) <= RegionDragThreshold * Ui;
            _regionGesture = _hasSelection ? RegionGesture.PressedOutside : RegionGesture.Drawing;
            _selection = _hasSelection ? _dragStartSelection : candidate;
            return;
        }
        if (_regionGesture == RegionGesture.PressedTarget)
        {
            var dx = (double)point.X - _anchor.X;
            var dy = (double)point.Y - _anchor.Y;
            var threshold = RegionDragThreshold * Ui;
            if (dx * dx + dy * dy <= threshold * threshold) return;
            _regionGesture = RegionGesture.Drawing;
            ResetHoverPreview();
        }
        _selection = Normalize(_anchor, point);
    }

    protected override void OnMouseMove(MouseEventArgs e) => MovePointer(e.Location);

    private void MovePointer(Point location)
    {
        var previous = _cursor;
        var previousSelection = _selection;
        _cursor = Clamp(location);
        if (_toolbarDrag is not null) { MoveToolbar(_cursor); return; }
        UpdateHandleHover(OverToolbarHandle(_cursor));
        if (previous != _cursor) QueueMagnifierFrame();
        UpdateToolbarPointer(ToolbarHitTest(_cursor), Control.MouseButtons.HasFlag(MouseButtons.Left) ? _bar.PressedItem : null);
        if (_annotationDrag is not null)
        {
            DragAnnotation(_cursor, (ModifierKeys & Keys.Shift) != 0);
            return;
        }
        if (SelectionSizeHit(previous) != SelectionSizeHit(_cursor)) Invalidate(BadgePaintBounds(_selectionSizeBadge));

        if (_selectingEditorText && _ime is not null)
        {
            using var graphics = CreateGraphics();
            var index = TextEditLayout.HitTest(graphics, _textFont!, _textText, _textAnchor, TextScale, _cursor);
            _ime.Select(Math.Min(index, _editorSelectionAnchor), Math.Abs(index - _editorSelectionAnchor));
            RestartCaret(); RefreshText(); UpdateCursor(); return;
        }

        if (_slider is not null)
        {
            _bar.SetSlider(_slider, _cursor);
            Invalidate();
            return;
        }
        if (_ocrMode || _recognitionBusy)
        {
            if (_selectingText && _ocrDocument is not null)
            {
                _ocrEnd = _ocrDocument.HitTest(new PointF(_cursor.X - _ocrCrop.X, _cursor.Y - _ocrCrop.Y), nearest: true);
                Invalidate(_selection);
            }
            UpdateCursor();
            UpdateHint();
            return;
        }
        UpdateHint();

        if (_current != null && _dragMode == 1)
        {
            if (_current is MarkerShape { TextRuns: not null } marker)
            {
                InvalidateMarker(_bar.TextMarker.Extend(marker, _cursor));
                return;
            }
            if (StrokeSampler.Supports(_current))
            {
                var damage = _strokeSampler.Append(_current, this, location, Clamp, finish: false);
                if (PreviewStroke)
                {
                    var dirty = Rectangle.Intersect(damage, Crop);
                    if (dirty.Width > 0 && dirty.Height > 0) Invalidate(dirty);
                    return;
                }
            }
            else _current.DragTo(AnnotationDragPoint(_cursor, (ModifierKeys & Keys.Shift) != 0));
            _annotationDirty = true;
            if (_recordingLive) Invalidate(_selection); else Repaint();
        }
        else if (IsPickingRegion)
        {
            UpdateRegionGesture(_cursor);
            UpdateCrosshair();
            Repaint(previousSelection);
        }
        else if (_dragMode == 2)
        {
            var dx = _cursor.X - _dragStartCursor.X;
            var dy = _cursor.Y - _dragStartCursor.Y;

            if (_pinSource != null)
            {
                MoveEditingPin(dx, dy);
                return;
            }
            var limit = SelectionLimits;
            _selection = new Rectangle(
                Math.Clamp(_dragStartSelection.X + dx, limit.Left, limit.Right - _dragStartSelection.Width),
                Math.Clamp(_dragStartSelection.Y + dy, limit.Top, limit.Bottom - _dragStartSelection.Height),
                _dragStartSelection.Width,
                _dragStartSelection.Height);

            Repaint(previousSelection);
        }
        else if (_dragMode >= 3)
        {
            ResizeSelection(_dragMode - 3);
            UpdateCrosshair();
            Repaint(previousSelection);
        }
        else
        {
            UpdateCursor();

            if (!_hasSelection)
            {
                UpdateTarget();
                RepaintCrosshair(previous);
            }
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right && _pinSource == null)
        {
            if (!_cancelOnRightRelease) return;
            _cancelOnRightRelease = false;
            Capture = false;
            Cancel();
            return;
        }
        if (_toolbarDrag is not null && e.Button == MouseButtons.Left)
        {
            _cursor = Clamp(e.Location);
            MoveToolbar(_cursor);
            EndToolbarDrag(cancel: false);
            return;
        }
        UpdateToolbarPointer(ToolbarHitTest(Clamp(e.Location)), null);
        if (_annotationDrag is not null && e.Button == MouseButtons.Left)
        {
            DragAnnotation(Clamp(e.Location), (ModifierKeys & Keys.Shift) != 0);
            FinishAnnotationDrag(cancel: false);
            return;
        }
        if (_sizeBadgePressed && e.Button == MouseButtons.Left)
        {
            _sizeBadgePressed = false;
            if (SelectionSizeHit(e.Location))
            {
                _sizeEditorOpen = true;
                // Open after WinForms finishes the click and releases mouse capture.
                BeginInvoke(EditSelectionSize);
            }
            Capture = false;
            if (CanPreviewTarget) ScheduleCaptureFrame();
            return;
        }
        if (_selectingEditorText)
        {
            _selectingEditorText = false; Capture = false; _ime?.Focus(); return;
        }
        if (_slider is { } slider)
        {
            _slider = null;
            CommitAnnotationSlider(slider);
            Capture = false;
            return;
        }
        if (_ocrMode || _recognitionBusy)
        {
            _selectingText = false;
            Capture = false;
            return;
        }
        if (_current != null && _dragMode == 1 && e.Button == MouseButtons.Left)
        {
            if (_current is MarkerShape { TextRuns: not null } marker)
                _bar.TextMarker.Extend(marker, Clamp(e.Location));
            else if (StrokeSampler.Supports(_current))
                _strokeSampler.Append(_current, this, e.Location, Clamp, finish: true);
            else _current.DragTo(AnnotationDragPoint(Clamp(e.Location), (ModifierKeys & Keys.Shift) != 0));
            if (!_current.IsEmpty)
            {
                SaveUndo();
                _bar.Steps.Add(_shapes, _current);
            }

            _current = null;
            _dragMode = 0;
            Capture = false;
            InvalidateAnnotations();
            return;
        }

        if (IsPickingRegion && e.Button == MouseButtons.Left)
        {
            _cursor = Clamp(e.Location);
            UpdateRegionGesture(_cursor);
            if (_regionGesture == RegionGesture.PressedOutside)
            {
                CancelSelectionDrag();
                return;
            }
            if (!_dragStartSelection.IsEmpty)
            {
                SaveSelectionUndo(_dragStartSelection);
                SelectionRatio = Size.Empty;
                _shapes.Clear();
                _bar.Steps.Next = StepNumbering.Min;
                ActivateTool(ToolKind.None);
            }
            _hasSelection = _regionGesture == RegionGesture.PressedTarget || _selection.Width >= 3 && _selection.Height >= 3;
            _regionGesture = RegionGesture.Idle;
            ResetHoverPreview();
            Capture = false;
            if (!_hasSelection)
            {
                _selection = Rectangle.Empty;
                UpdateTarget();
            }
            CompleteSelectionChange();
            return;
        }

        if (_dragMode >= 2 && e.Button == MouseButtons.Left)
        {
            MovePointer(e.Location);
            var movedPin = _pinSource != null && _dragMode == 2;
            _dragMode = 0;
            Capture = false;
            if (movedPin || _selection == _dragStartSelection)
            {
                UpdateCrosshair();
                QueueMagnifierFrame();
                Invalidate();
                return;
            }
            SaveSelectionUndo(_dragStartSelection);
            CompleteSelectionChange();
        }
    }

    private void CompleteSelectionChange()
    {
        // A plugin consumes physical bounds and captures the live desktop after this overlay closes.
        if (_pluginRegionOnly && _hasSelection)
        {
            var region = Crop;
            if (Plugins.PluginHostServices.RegionSelectionError(region) is { } error)
            {
                _hasSelection = false;
                _selection = Rectangle.Empty;
                UpdateTarget();
                _toolTip.Show(error, this, _cursor, 2000);
            }
            else
            {
                region.Offset(_virtual.Location);
                SelectedPluginRegion = region;
                _finished = true;
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
        }
        UpdateShortcutHint();
        UpdateCrosshair();
        QueueMagnifierFrame();
        Invalidate();
        RefreshTextMarker();
        if (TranslationVisible) { RefreshTranslationSelection(); return; }
        if (!_hasSelection) return;
        if (_translationCapture) _ = TranslateSelectionAsync();
        else if (_ocrCapture || _qrCaptureOnly) _ = RecognizeSelectionAsync(ocr: _ocrCapture);
        else if (_snipCompletion == SnipCompletion.CopyAndExit) Copy();
        else if (_snipCompletion == SnipCompletion.CopyAndEdit) CopySelectionToClipboard();
    }

    private void EditSelectionSize()
    {
        try
        {
            if (_pluginPanel is not null || _finished || IsDisposed) return;
            _toolTip.Hide(this);
            var region = VisibleRegion;
            var size = region.IsEmpty ? CaptureRegionForm.DefaultRegionSize(_initialSizeViewport.Size) : region.Size;
            if (_pinSource != null) size = SourceCrop(region).Size;
            using var dialog = new CaptureRegionForm(_settings, size, _pinSource?.Size ?? _virtual.Size, SelectionRatio) { TopMost = TopMost };
            if (dialog.ShowDialog(this) != DialogResult.OK || _finished || IsDisposed) return;

            size = dialog.RegionSize;
            if (_pinSource != null) size = PinDisplaySize(size);
            var origin = !region.IsEmpty ? region.Location : new Point(
                _initialSizeViewport.Left + (_initialSizeViewport.Width - size.Width) / 2,
                _initialSizeViewport.Top + (_initialSizeViewport.Height - size.Height) / 2);
            var limit = SelectionLimits;
            var bounds = new Rectangle(Math.Clamp(origin.X, limit.Left, limit.Right - size.Width),
                Math.Clamp(origin.Y, limit.Top, limit.Bottom - size.Height), size.Width, size.Height);
            if (_hasSelection && _selection == bounds)
            {
                // Locking or unlocking an already matching size needs no OCR or translation refresh.
                if (SelectionRatio != dialog.SelectedRatio)
                {
                    SaveSelectionUndo(_selection);
                    SelectionRatio = dialog.SelectedRatio;
                }
                return;
            }

            CommitText();
            if (_ocrMode) ExitRecognition();
            if (_hasSelection) SaveSelectionUndo(_selection);
            ClearQrResult();
            SelectionRatio = dialog.SelectedRatio;
            _selection = bounds;
            _hasSelection = true;
            _annotationDirty = true;
            CompleteSelectionChange();
        }
        finally
        {
            _sizeEditorOpen = false;
            if (!_finished && !IsDisposed && CanPreviewTarget) ScheduleCaptureFrame();
            RestoreEditorFocus();
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture) return;
        _cancelOnRightRelease = false;
        if (_toolbarDrag is not null) EndToolbarDrag(cancel: true);
        if (_annotationDrag is not null) FinishAnnotationDrag(cancel: true);
        if (_sizeBadgePressed)
        {
            _sizeBadgePressed = false;
            if (!_finished && CanPreviewTarget) ScheduleCaptureFrame();
        }
        if (IsPickingRegion || _dragMode >= 2) CancelSelectionDrag();
        if (_dragMode == 1)
        {
            _current = null;
            _dragMode = 0;
            InvalidateAnnotations();
        }
    }

    private void CancelSelectionDrag()
    {
        if (_pinSource != null && _dragMode == 2) MoveEditingPin(0, 0);
        _regionGesture = RegionGesture.Idle;
        _dragMode = 0;
        _selection = _dragStartSelection;
        _hasSelection = !_selection.IsEmpty;
        ResetHoverPreview();
        Capture = false;
        UpdateShortcutHint();
        UpdateCrosshair();
        QueueMagnifierFrame();
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (_ocrMode || _recognitionBusy) return;
        if (_bar.Tool == ToolKind.Text || _activeText is not null) return;
        if (!_hasSelection || _ime != null) return;

        var p = Clamp(CursorToLocal());

        // A double-click on the toolbar is the user cycling the line width (or
        // picking two colours in a row), not "copy this selection" — committing
        // here used to close the overlay right after the first real click.
        if (ToolbarContains(p) || SelectionSizeHit(p) || _annotationDrag is not null || HitAnnotation(p) is not null) return;

        // Same for the dimmed desktop outside the selection.
        if (!_selection.Contains(p) || HitAnchor(p) >= 0) return;

        if (_pinSource != null) TryPinSelection();
        else ExecuteAction(_settings.DoubleClickAction, _settings.DoubleClickExit);
    }

    protected override bool ProcessCmdKey(ref Message m, Keys keyData)
    {
        if (_bar.NumberEditor?.Editing == true) return base.ProcessCmdKey(ref m, keyData);
        if (_toolbarDrag is not null)
        {
            if (keyData == Keys.Escape) EndToolbarDrag(cancel: true);
            return true;
        }
        if (IsPickingRegion || _dragMode >= 2)
        {
            if (keyData == Keys.Escape) { CancelSelectionDrag(); return true; }
            if (keyData == (Keys.Control | Keys.A)) CancelSelectionDrag();
            else if ((keyData & Keys.KeyCode) != Keys.ShiftKey) return true;
        }
        if (_dragMode == 1 && (keyData & Keys.KeyCode) != Keys.ShiftKey)
        {
            if ((keyData & Keys.KeyCode) == Keys.Escape)
            {
                _current = null;
                _dragMode = 0;
                Capture = false;
                InvalidateAnnotations();
            }
            return true;
        }
        if (_pluginRegionOnly)
        {
            if (keyData == Keys.Escape) { Cancel(); return true; }
            if (keyData == (Keys.Control | Keys.A))
            {
                _selection = PointerDisplayBounds(_cursor);
                _hasSelection = !_selection.IsEmpty;
                CompleteSelectionChange();
                return true;
            }
            return TryNudgePointer(keyData) || base.ProcessCmdKey(ref m, keyData);
        }
        if (keyData == Keys.Escape && _translationPanel?.CollapseComparison() == true) return true;
        if (HandleToolbarKey(keyData)) return true;
        if (HandleAnnotationShortcut(keyData)) return true;
        if (_ime is null && keyData != Keys.None && HotkeyDefinitions.WithWindowsKey(keyData) == _settings.CopyCoordinatesHotkey)
        {
            _cursor = CursorToLocal();
            try { Clipboard.SetText(CoordinateText()); Toast.Show(ToastKind.Color, UiText.T("坐标已复制")); }
            catch (Exception ex) { Toast.Error(UiText.T("复制失败：") + ex.Message); }
            return true;
        }
        // RegisterHotKey normally routes this through TrayContext. Also handle
        // the configured key locally when the global registration is disabled.
        if (keyData != Keys.None && keyData == _settings.PinHotkey)
        {
            TryPinSelection();
            return true;
        }
        if (TranslationVisible && _ime is null && keyData == Keys.Escape) { CloseTranslation(); return true; }
        if (_qrText is not null)
        {
            if (keyData == (Keys.Control | Keys.C)) { CopyInlineQr(); return true; }
            if (keyData == Keys.Escape) { ClearQrResult(); Invalidate(); return true; }
        }
        if (_ocrMode || _recognitionBusy)
        {
            if (keyData == Keys.Escape) { ExitRecognition(); return true; }
            if (!_recognitionBusy && keyData == (Keys.Control | Keys.C)) { CopyOcrText(allIfUnselected: true); return true; }
            if (!_recognitionBusy && keyData == (Keys.Control | Keys.A) && _ocrDocument is not null)
            {
                _ocrAnchor = 0;
                _ocrEnd = _ocrDocument.Characters.Count - 1;
                _bar.ResultCopied = false;
                Invalidate();
            }
            // Recognition must never fall through to screenshot copy / confirm
            // or editing shortcuts while the text overlay is active.
            return true;
        }
        if (_ime != null)
        {
            // The sink is 1x1 px: let it swallow text editing keys, but keep
            // Escape/Enter meaningful for the text tool itself.
            if (keyData == Keys.Escape)
            {
                CancelText();
                return true;
            }

            return base.ProcessCmdKey(ref m, keyData);
        }

        if (TryNudgePointer(keyData)) return true;

        if (keyData == Keys.Escape)
        {
            if (SelectedAnnotation is not null) SelectAnnotation(null);
            else if (_bar.Tool != ToolKind.None)
            {
                ActivateTool(ToolKind.None);
            }
            else
            {
                if (_pinSource != null || !_settings.ConfirmEscape || MessageBox.Show(this, UiText.T("退出当前截图？"), UiText.T("取消截图"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) Cancel();
                return true;
            }

            InvalidateAnnotations();
            return true;
        }

        if (keyData == Keys.Enter)
        {
            if (_translationCapture) { if (!TranslationVisible) _ = TranslateSelectionAsync(); return true; }
            if (_ocrCapture || _qrCaptureOnly) { _ = RecognizeSelectionAsync(ocr: _ocrCapture); return true; }
            if (_pinSource != null) TryPinSelection();
            else ExecuteAction(_settings.EnterAction, _settings.EnterExit);
            return true;
        }
        if (keyData == (Keys.Control | Keys.Shift | Keys.S)) { ExecuteAction(CaptureAction.QuickSave, CloseAfterSave); return true; }

        // Ctrl+T remains an in-capture alias for the pin action.
        if (keyData == (Keys.Control | Keys.T))
        {
            TryPinSelection();
            return true;
        }

        if (keyData == (Keys.Control | Keys.Z))
        {
            Undo();
            return true;
        }

        if (keyData == (Keys.Control | Keys.Y) || keyData == (Keys.Control | Keys.Shift | Keys.Z))
        {
            Redo();
            return true;
        }

        if (keyData == (Keys.Control | Keys.C))
        {
            Copy();
            return true;
        }

        if (keyData == (Keys.Control | Keys.S))
        {
            SaveAs();
            return true;
        }

        if (keyData == (Keys.Control | Keys.A))
        {
            if (_pluginPanel is not null) return true;
            var fullScreen = SelectionLimits;
            if (_selection == fullScreen) return true;
            var firstSelection = !_hasSelection;
            if (_hasSelection) SaveSelectionUndo(_selection);
            ClearQrResult();
            SelectionRatio = Size.Empty;
            _selection = fullScreen;
            _hasSelection = true;
            if (firstSelection && _snipCompletion != SnipCompletion.Edit)
            {
                CompleteSelectionChange();
                return true;
            }
            UpdateCrosshair();
            QueueMagnifierFrame();
            RefreshTranslationSelection();
            RefreshTextMarker();
            InvalidateAnnotations();
            return true;
        }

        if (_hasSelection && keyData == Keys.R) { SetTool(ToolKind.Rectangle); return true; }
        if (_hasSelection && keyData == Keys.E) { SetTool(ToolKind.Ellipse); return true; }
        if (_hasSelection && keyData == Keys.N) { SetTool(ToolKind.Step); return true; }
        if (_hasSelection && keyData == Keys.A) { SetTool(ToolKind.Arrow); return true; }
        if (_hasSelection && keyData == Keys.P) { SetTool(ToolKind.Pen); return true; }
        if (_hasSelection && keyData == Keys.H) { SetTool(ToolKind.Marker); return true; }
        if (_hasSelection && keyData == Keys.X) { SetTool(ToolKind.Eraser); return true; }
        if (_hasSelection && keyData == Keys.T) { SetTool(ToolKind.Text); return true; }
        if (_hasSelection && keyData == Keys.M) { SetTool(ToolKind.Mosaic); return true; }

        if ((keyData & Keys.KeyCode) == Keys.C && (keyData & Keys.Control) == 0)
        {
            var point = MagnifierVisible ? Clamp(CursorToLocal()) : _cursor;
            if (_pinSource != null)
            {
                if (!_pinFrame.Contains(point)) return true;
                point -= (Size)_pinFrame.Location;
            }
            var color = _screenshot.GetPixel(point.X, point.Y);
            try { Clipboard.SetText(ColorValue(color)); Toast.Show(ToastKind.Color, UiText.T("颜色已复制：") + ColorValue(color)); }
            catch { Toast.Error(UiText.T("复制颜色失败，请重试")); }
            return true;
        }

        return base.ProcessCmdKey(ref m, keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.ShiftKey && CanConstrainAnnotationResize)
        {
            DragAnnotation(_cursor, constrain: true);
            e.SuppressKeyPress = true;
            return;
        }
        if (e.KeyCode == Keys.ShiftKey && DrawingRectangleOrEllipse)
        {
            _current!.DragTo(AnnotationDragPoint(_cursor, constrain: true));
            e.SuppressKeyPress = true;
            InvalidateAnnotations();
            return;
        }
        if (e.KeyCode == Keys.ShiftKey && MagnifierVisible)
        {
            _hexColor = !_hexColor;
            e.SuppressKeyPress = true;
            QueueMagnifierFrame();
            return;
        }
        if (_pinSource == null && e.KeyCode == Keys.Menu && !TranslationVisible)
        {
            _showMagnifier = true;
            UpdateCrosshair();
            QueueMagnifierFrame();
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.ShiftKey && CanConstrainAnnotationResize)
            DragAnnotation(_cursor, constrain: e.Shift);
        if (e.KeyCode == Keys.ShiftKey && DrawingRectangleOrEllipse)
        {
            _current!.DragTo(AnnotationDragPoint(_cursor, constrain: e.Shift));
            InvalidateAnnotations();
        }
        if (e.KeyCode == Keys.Menu)
        {
            _showMagnifier = false;
            UpdateCrosshair();
            QueueMagnifierFrame();
        }

        base.OnKeyUp(e);
    }

    // --------------------------------------------------------------- toolbar

    private void SetTool(ToolKind tool)
    {
        CommitText();
        ActivateTool(_bar.Tool == tool ? ToolKind.None : tool);
    }

    private void ActivateTool(ToolKind tool)
    {
        ClearQrResult();
        _selectedAnnotation = null;
        _activeText = null;
        if (_bar.Tool == ToolKind.Marker && tool != ToolKind.Marker) { _markerColor = _bar.Color; _bar.Color = _drawingColor; }
        if (tool == ToolKind.Marker && _bar.Tool != ToolKind.Marker) { _drawingColor = _bar.Color; _bar.Color = _markerColor; }
        _bar.Tool = tool;
        RefreshTextMarker();
        Invalidate();
    }

    private async void Command(string id)
    {
        if (ScreenshotPluginIds.Contains(id) && ScreenshotPluginRequested is { } docked)
        {
            if (_dockedCommandActive) return;
            _dockedCommandActive = true;
            try { await docked(id); }
            catch (Exception error) { if (!IsDisposed) Program.Report(error); }
            finally { _dockedCommandActive = false; }
            return;
        }
        if (PluginButtons.Any(p => p.Id == id))
        {
            var bounds = new Rectangle(_selection.X + _virtual.X, _selection.Y + _virtual.Y, _selection.Width, _selection.Height);
            if (_dockedCommandActive) return;
            if (_pinSource != null)
            {
                CommitText();
                if (_pinPlugins != null)
                    await _pinPlugins.ExecuteImageCommandAsync(id, () => new(RenderComposite(Crop), bounds));
                return;
            }
            Cancel();
            PluginRequested?.Invoke(id, bounds);
            return;
        }
        if (id == "colorcur")
        {
            using var picker = new ColorDialog { Color = _bar.Color, FullOpen = true, AnyColor = true };
            _colorPickerOpen = true;
            try
            {
                if (picker.ShowDialog(this) == DialogResult.OK)
                {
                    _bar.Color = picker.Color;
                    RestyleText();
                    ChangeAnnotationStyle<Shape>(shape => shape.Color != _bar.Color, shape => shape.Color = _bar.Color);
                }
            }
            finally
            {
                _colorPickerOpen = false;
                RestoreEditorFocus();
                Invalidate();
            }
            return;
        }

        if (id.StartsWith("color", StringComparison.Ordinal) &&
            int.TryParse(id[5..], out var colorIndex) &&
            colorIndex >= 0 && colorIndex < AnnotationBar.Palette.Length)
        {
            _bar.Color = AnnotationBar.Palette[colorIndex];
            RestyleText();
            ChangeAnnotationStyle<Shape>(shape => shape.Color != _bar.Color, shape => shape.Color = _bar.Color);
            Invalidate();
            return;
        }

        switch (id)
        {
            case "rect": SetTool(ToolKind.Rectangle); return;
            case "ellipse": SetTool(ToolKind.Ellipse); return;
            case "step": SetTool(ToolKind.Step); return;
            case "arrow": SetTool(ToolKind.Arrow); return;
            case "pen": SetTool(ToolKind.Pen); return;
            case "marker": SetTool(ToolKind.Marker); return;
            case "eraser": SetTool(ToolKind.Eraser); return;
            case "text": SetTool(ToolKind.Text); return;
            case "mosaic": SetTool(ToolKind.Mosaic); return;
            case "ocr": CloseTranslation(); _ = RecognizeSelectionAsync(ocr: true); return;
            case "qr": CloseTranslation(); _ = RecognizeSelectionAsync(ocr: false); return;
            case "translate": if (TranslationVisible) CloseTranslation(); else _ = TranslateSelectionAsync(); return;
            case "resultcopy": CopyInlineQr(); return;

            case "width": case "stepsize": ShowWidthPicker(id); return;
            case "fontsize": ShowSizePicker(); return;
            case "fontfamily": ShowFontPicker(); return;
            case "stepstart": _bar.NumberEditor?.Begin(); return;
            case "stepstyle": case "stepsequence":
                var selectedStep = _selectedAnnotation as StepShape;
                var recorded = false;
                AnnotationOptions.ShowStepOption(this, _bar, id, TrackOptionMenu, () =>
                {
                    if (selectedStep is null || !ReferenceEquals(selectedStep, _selectedAnnotation)) return;
                    if (!recorded) { SaveUndo(); recorded = true; }
                    _bar.Steps.Restyle(_shapes, selectedStep, _bar);
                    InvalidateAnnotations();
                });
                return;
            case "arrowstyle": ShowArrowPicker(); return;
            case "modebrush": case "modeline": case "moderect": case "modetext":
                _selectedAnnotation = null;
                _bar.SetAreaMode(id);
                if (_recordingLive && _bar.MarkingText) _bar.TextMarker.Clear();
                RefreshTextMarker();
                Invalidate(); return;
            case "opacity": case "strength":
                _slider = id;
                _bar.SetSlider(id, _cursor);
                Capture = true;
                Invalidate(); return;

            case "fill":
                _bar.Fill = !_bar.Fill;
                ChangeAnnotationStyle<Shape>(shape => shape.Fill != _bar.Fill, shape => shape.Fill = _bar.Fill);
                Invalidate();
                return;

            case "bold":
                _bar.Bold = !_bar.Bold;
                RestyleText();
                Invalidate();
                return;

            case "italic":
                _bar.Italic = !_bar.Italic;
                RestyleText();
                Invalidate();
                return;

            case "undo": Undo(); return;
            case "redo": Redo(); return;
            case "save": SaveAs(); return;
            case "quicksave": ExecuteAction(_settings.EnterAction, _settings.EnterExit); return;
            case "copy": Copy(); return;
            case "close": Cancel(); return;

            case "finish" when _pinSource != null:
            case "pin":
                TryPinSelection();
                return;
        }
    }

    private void Undo()
    {
        CommitText();
        if (!CanRestore(_undo)) return;
        _redo.Push(Snapshot());
        RestoreEdit(_undo.Pop());
    }

    private void Redo()
    {
        CommitText();
        if (!CanRestore(_redo)) return;

        _undo.Push(Snapshot());
        RestoreEdit(_redo.Pop());
    }

    private bool CanRestore(Stack<EditState> history) => history.TryPeek(out var state)
        && (_pluginPanel is null || state.Selection == _selection);

    private EditState Snapshot(Rectangle? selection = null) =>
        EditState.Capture(selection ?? _selection, _shapes, _bar.Steps.Next, SelectionRatio, _pinFrame.Location);
    private void SaveUndo() => SaveSelectionUndo(_selection);
    private void SaveSelectionUndo(Rectangle selection)
    {
        ClearQrResult();
        _undo.Push(Snapshot(selection));
        _redo.Clear();
        _annotationDirty = true;
    }

    private void RestoreEdit(EditState state)
    {
        ClearQrResult();
        var selection = state.Selection;
        if (_pinSource != null && state.PinOrigin != _pinFrame.Location)
        {
            selection.Offset(_pinFrame.X - state.PinOrigin.X, _pinFrame.Y - state.PinOrigin.Y);
            TranslatePinShapes(state.Shapes, new Rectangle(state.PinOrigin, _pinFrame.Size), _pinFrame);
        }
        var changed = _selection != selection;
        _selection = selection;
        SelectionRatio = state.SelectionRatio;
        if (changed)
        {
            RefreshTranslationSelection();
            RefreshTextMarker();
        }
        _bar.Steps.Next = state.NextStep;
        _shapes.Clear(); _shapes.AddRange(state.Shapes); _activeText = null;
        _selectedAnnotation = null;
        InvalidateAnnotations();
    }
    private void InvalidateAnnotations() { _annotationDirty = true; Invalidate(); }

    private void InvalidateMarker(RectangleF bounds)
    {
        if (bounds.IsEmpty) return;
        if (!PreviewStroke) _annotationDirty = true;
        Invalidate(Rectangle.Intersect(Crop, Rectangle.Inflate(Rectangle.Round(bounds), 2, 2)));
    }

    private Bitmap GetAnnotationLayer(Rectangle crop)
    {
        if (!_annotationDirty && _annotationCrop == crop && _annotationLayer is not null)
            return _annotationLayer;

        var current = PreviewStroke ? null : _current;
        var bounds = _recordingLive ? crop : AnnotationGeometry.LayerBounds(crop, _shapes, current);
        if (_annotationLayer?.Size != bounds.Size)
        {
            _annotationLayer?.Dispose();
            _annotationLayer = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb);
            _annotationLayer.SetResolution(DeviceDpi, DeviceDpi);
        }
        _annotationCrop = crop;
        _annotationBounds = bounds;
        AnnotationRenderer.RenderLayer(_annotationLayer, bounds, _liveSource ?? _screenshot,
            _shapes.Where(shape => !ReferenceEquals(shape, _editingText)), current, _liveSource is null ? _pinFrame.Location : crop.Location);
        _annotationDirty = false;
        return _annotationLayer;
    }

    private TextShape? HitText(Point p)
    {
        using var g = CreateGraphics();
        return _shapes.OfType<TextShape>().LastOrDefault(text => text.Bounds(g).Contains(p));
    }
    private void LoadTextStyle(TextShape text)
    {
        _bar.FontFamily = text.FontFamily; _bar.FontSize = text.FontSize;
        _bar.Bold = text.Bold; _bar.Italic = text.Italic; _bar.Color = text.Color;
    }

    private string CoordinateText(Point? point = null)
    {
        var position = point ?? _cursor;
        var absolute = Localization.LanguageService.Format("屏幕 ({0}, {1})", position.X + _virtual.X, position.Y + _virtual.Y);
        return _hasSelection ? Localization.LanguageService.Format("{0}\n选区 ({1}, {2})", absolute, position.X - _selection.X, position.Y - _selection.Y) : absolute;
    }

    private string ColorValue(Color color) => _settings.FormatColor(color, _hexColor);

    private void ResetTargetWheel()
    {
        _targetCandidates.Clear();
        _wheelTargetSelected = false;
        _targetBeforeFullScreen = Rectangle.Empty;
        _targetWheelRemainder = _targetWheelSteps = 0;
    }

    private void UpdateTarget()
    {
        if (_finished || _targets is null || _hasSelection || IsPickingRegion) return;
        var screen = new Point(_cursor.X + _virtual.X, _cursor.Y + _virtual.Y);
        var moved = _targetCandidatePoint != screen;
        var releaseWheelTarget = moved && _wheelTargetSelected;
        if (moved)
        {
            _targetCandidatePoint = screen;
            _targetPointChangedAt = Environment.TickCount64;
            ResetTargetWheel();
        }
        var nativeCandidates = _settings.DetectElements ? _targetCandidates : null;
        var native = _targets.NativeAt(screen, _settings.DetectElements, nativeCandidates);
        var changedNativeTarget = native != _nativeTarget;
        if (changedNativeTarget && !moved)
        {
            ResetTargetWheel();
            // The native chain was added to the previous scope's candidates.
            if (nativeCandidates is not null) native = _targets.NativeAt(screen, true, nativeCandidates);
        }
        _nativeTarget = native;
        var known = _settings.DetectElements ? KnownTargetAt(native, screen) : Rectangle.Empty;
        if (!known.IsEmpty) _targetCandidates.Add(known);
        var cached = Rectangle.Empty;
        var complete = false;
        if (_automation is not null && native.Window != 0)
            cached = _automation.CachedBounds(native.Window, screen, _targetCandidates, out complete);
        _hoverHitResolved = complete;
        if (!cached.IsEmpty && (known.IsEmpty || TargetArea(cached) < TargetArea(known))) known = cached;
        if (TargetArea(known) >= TargetArea(native.Bounds)) known = Rectangle.Empty;
        if (!_wheelTargetSelected)
        {
            var target = LocalTarget(known.IsEmpty ? native.Bounds : known);
            if (changedNativeTarget || releaseWheelTarget || !_settings.DetectElements || !_hoverTarget.Contains(_cursor)
                || !known.IsEmpty && TargetArea(target) < TargetArea(_hoverTarget))
                SetHoverTarget(target);
            else if (moved && _hoverParentReadyAt != 0)
                SetHoverTarget(_hoverTarget);
        }
        QueueTargetQueries(complete);
    }

    private async Task UpdateTargetAfterWarmup(Task warmup)
    {
        await Task.WhenAny(warmup);
        // Resolve from the current pointer. The warmup only supplies cached geometry.
        if (!IsDisposed) UpdateTarget();
    }

    private void QueueTargetQueries(bool automationComplete)
    {
        if (_finished || IsPickingRegion || _hasSelection || !_settings.DetectElements || _nativeTarget.Window == IntPtr.Zero
            || _targetCandidatePoint is not Point point) return;
        var query = (Point: point, Hit: _nativeTarget);
        var now = Environment.TickCount64;
        var window = query.Hit.Window;
        var automation = _automation!;
        if (!automationComplete && !_automationQueryRunning && _initialAutomationWarmup is not { IsCompleted: false }
            && (_lastResolvedAutomation != query || now - _lastAutomationResolvedAt >= 350))
        {
            // The in-flight query can fill the shared tree. Once it returns,
            // only the current pointer gets another request.
            _automationQueryRunning = true;
            QueueTargetQuery(query, (hit, p, candidates) => automation.Bounds(hit.Window, p, hit.WindowBounds, candidates),
                () =>
                {
                    _automationQueryRunning = false;
                    _lastResolvedAutomation = query;
                    _lastAutomationResolvedAt = Environment.TickCount64;
                });
        }

        // Legacy accessibility fills gaps left by UIA after the pointer settles.
        if (now - _targetPointChangedAt >= 80 && _hoverTarget == LocalTarget(query.Hit.Bounds)
            && _accessibleWindows.Count < 2 && !_accessibleWindows.Contains(window)
            && (_lastResolvedTarget != query || now - _lastTargetResolvedAt >= 350))
        {
            _accessibleWindows.Add(window);
            QueueTargetQuery(query, DesktopTargets.AccessibleAt, () =>
            {
                _accessibleWindows.Remove(window);
                _lastResolvedTarget = query;
                _lastTargetResolvedAt = Environment.TickCount64;
            });
        }
    }

    private void QueueTargetQuery((Point Point, DesktopTargets.NativeHit Hit) query,
        Func<DesktopTargets.NativeHit, Point, ISet<Rectangle>, Rectangle> probe, Action completed)
    {
        _ = Task.Run(() =>
        {
            var candidates = new HashSet<Rectangle>();
            return (Target: probe(query.Hit, query.Point, candidates), Candidates: candidates);
        }).ContinueWith(task =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(() =>
            {
                completed();
                if (task.IsCompletedSuccessfully)
                    ApplyResolvedTarget(query.Point, query.Hit, task.Result.Target, task.Result.Candidates);
                if (query.Point != _targetCandidatePoint || query.Hit != _nativeTarget)
                    UpdateTarget();
            }); } catch (InvalidOperationException) { }
        });
    }

    private Rectangle PointerDisplayBounds(Point localPoint) =>
        LocalTarget(Screen.FromPoint(new Point(localPoint.X + _virtual.X, localPoint.Y + _virtual.Y)).Bounds);

    private Rectangle LocalTarget(Rectangle screenTarget)
    {
        if (screenTarget.IsEmpty) return Rectangle.Empty;
        screenTarget.Offset(-_virtual.X, -_virtual.Y);
        return Rectangle.Intersect(screenTarget, new Rectangle(Point.Empty, _virtual.Size));
    }

    private void ApplyResolvedTarget(Point requestedPoint, DesktopTargets.NativeHit requestedTarget,
        Rectangle element, HashSet<Rectangle> candidates)
    {
        if (_finished || _hasSelection || IsPickingRegion || !_settings.DetectElements || requestedTarget != _nativeTarget
            || _targetCandidatePoint is not Point currentPoint) return;
        // The capture is frozen. A verified element can be reused anywhere inside
        // its bounds while the native window and control still match.
        if (element.Contains(requestedPoint) && TargetArea(element) < TargetArea(requestedTarget.Bounds))
        {
            var known = (requestedTarget, element);
            if (!_knownTargets.Contains(known))
            {
                if (_knownTargets.Count == KnownTargetLimit) _knownTargets.RemoveAt(0);
                _knownTargets.Add(known);
            }
        }
        if (!element.Contains(currentPoint) && requestedPoint != currentPoint) return;
        foreach (var candidate in candidates)
            if (candidate.Contains(currentPoint)) _targetCandidates.Add(candidate);
        var next = LocalTarget(element);
        if (!_wheelTargetSelected && next.Contains(_cursor)
            && (!_hoverTarget.Contains(_cursor) || TargetArea(next) < TargetArea(_hoverTarget)))
            SetHoverTarget(next);
        ApplyTargetWheel();
    }

    private Rectangle KnownTargetAt(DesktopTargets.NativeHit hit, Point point)
    {
        var best = Rectangle.Empty;
        for (int i = _knownTargets.Count - 1; i >= 0; i--)
        {
            var known = _knownTargets[i];
            if (known.Hit == hit && known.Bounds.Contains(point)
                && (best.IsEmpty || TargetArea(known.Bounds) < TargetArea(best)))
                best = known.Bounds;
        }
        return best;
    }

    private static long TargetArea(Rectangle bounds) => (long)bounds.Width * bounds.Height;

    private static bool EnclosesTarget(Rectangle outer, Rectangle inner)
    {
        // Native list bounds can clip the scroll gutter off accessibility item bounds.
        var area = TargetArea(inner);
        return area > 0 && TargetArea(outer) > area
            && TargetArea(Rectangle.Intersect(outer, inner)) >= area - area / 10;
    }

    private void SetHoverTarget(Rectangle next)
    {
        var window = _nativeTarget.Window;
        bool unchanged = next == _hoverTarget && window == _hoverPreviewWindow;
        if (unchanged && _hoverParentReadyAt == 0) return;
        _hoverTarget = next;

        var previous = _hoverPreviewTarget;
        var previousWindow = _hoverPreviewWindow;
        // The latest child can be replaced by a gap hit before it gets painted.
        if (!_wheelTargetSelected && EnclosesTarget(next, previous) && IsHoverGap(next, previous, window, previousWindow))
        {
            var now = Environment.TickCount64;
            if (_hoverParentReadyAt == 0)
            {
                var grace = window == previousWindow ? HoverGapGraceMs : 24;
                _hoverParentReadyAt = now + grace;
            }
            if (now < _hoverParentReadyAt)
            {
                ScheduleCaptureFrame();
                return;
            }
        }

        _hoverParentReadyAt = 0;
        _hoverPreviewTarget = next;
        _hoverPreviewWindow = window;
        ScheduleCaptureFrame();
    }

    private bool IsHoverGap(Rectangle next, Rectangle previous, IntPtr window, IntPtr previousWindow)
    {
        if (window == previousWindow)
        {
            // Once the cached path resolves the point, only an edge-sized gap
            // needs protection. Blank space can expand as the pointer enters it.
            var gapLimit = _hoverHitResolved ? 8 : 24;
            var gap = Math.Min(Math.Min(previous.Width, previous.Height), (int)Math.Ceiling(gapLimit * Ui));
            if (TargetArea(next) < 4 * TargetArea(previous)) return false;
            if (Rectangle.Inflate(previous, gap, gap).Contains(_cursor)) return true;
            if (_automation is null || !_hoverHitResolved) return false;

            // A sweep can skip the adjacent row and land directly in its gap.
            // Use cached geometry around the pointer without calling the provider.
            var distance = (int)Math.Ceiling(8 * Ui);
            var screen = new Point(_cursor.X + _virtual.X, _cursor.Y + _virtual.Y);
            return HasNearbyChild(-distance, 0) || HasNearbyChild(distance, 0)
                || HasNearbyChild(0, -distance) || HasNearbyChild(0, distance);

            bool HasNearbyChild(int dx, int dy)
            {
                var probe = new Point(screen.X + dx, screen.Y + dy);
                var child = LocalTarget(_automation.CachedBounds(window, probe, null, out _));
                return !child.Contains(_cursor) && EnclosesTarget(next, child)
                    && TargetArea(next) >= 4 * TargetArea(child);
            }
        }

        var display = Screen.FromPoint(new Point(_cursor.X + _virtual.X, _cursor.Y + _virtual.Y));
        return next == LocalTarget(display.WorkingArea) || next == LocalTarget(display.Bounds);
    }

    private Rectangle HoverOutlineDirtyBounds(Rectangle target)
    {
        var previous = Rectangle.Round(_hoverOutlineFrame);
        var bounds = previous.IsEmpty ? target : target.IsEmpty ? previous : Rectangle.Union(previous, target);
        if (bounds.IsEmpty) return Rectangle.Empty;
        var margin = _settings.CaptureBorderWidth + 2;
        return Rectangle.Intersect(Rectangle.Inflate(bounds, margin, margin), new Rectangle(Point.Empty, _virtual.Size));
    }

    internal static Region CreateHoverDamage(Rectangle previous, Rectangle next, Rectangle viewport, int margin,
        Rectangle previousBadge, Rectangle nextBadge)
    {
        var damage = new Region(previous);
        damage.Xor(next);
        AddBorder(previous);
        AddBorder(next);
        // A badge can sit entirely outside the outline's damage region.
        damage.Union(BadgePaintBounds(previousBadge));
        damage.Union(BadgePaintBounds(nextBadge));
        damage.Intersect(viewport);
        return damage;

        void AddBorder(Rectangle bounds)
        {
            if (bounds.IsEmpty) return;
            using var border = new Region(Rectangle.Inflate(bounds, margin, margin));
            var interior = Rectangle.Inflate(bounds, -margin, -margin);
            if (interior.Width > 0 && interior.Height > 0) border.Exclude(interior);
            damage.Union(border);
        }
    }

    private void QueueMagnifierFrame()
    {
        if (!MagnifierVisible && _magnifierFrame is null) return;
        if (_magnifierFramePending && _captureFrames.Pending) return;
        _magnifierFramePending = true;
        ScheduleCaptureFrame();
    }

    private void ScheduleCaptureFrame()
    {
        var point = _magnifierFramePending ? Win32.CursorPosition() : new Point(_cursor.X + _virtual.X, _cursor.Y + _virtual.Y);
        if (_captureDisplay is null || !_captureDisplay.Bounds.Contains(point))
        {
            _captureDisplay = Screen.FromPoint(point);
            var device = _captureDisplay.DeviceName;
            if (!_captureDisplayPeriods.TryGetValue(device, out var period))
                _captureDisplayPeriods[device] = period = CaptureFrameScheduler.PeriodFor(device);
            if (period != _captureFramePeriod) _nextCaptureFrameAt = 0;
            _captureFramePeriod = period;
        }

        var now = Stopwatch.GetTimestamp();
        var pendingTarget = _hoverPreviewTarget != _hoverOutline.Target || _hoverPreviewWindow != _hoverOutline.Window;
        if (_magnifierFramePending || CanPreviewTarget
            && (pendingTarget || !_hoverOutline.IsComplete(_hoverPresentedAt)))
        {
            _captureFrames.Schedule(_nextCaptureFrameAt != 0 ? _nextCaptureFrameAt : now);
        }
        else if (CanPreviewTarget && _hoverParentReadyAt != 0)
        {
            var remainingMs = Math.Max(0, _hoverParentReadyAt - Environment.TickCount64);
            _captureFrames.Schedule(Math.Max(_nextCaptureFrameAt, now + remainingMs * Stopwatch.Frequency / 1000));
        }
        else
        {
            _captureFrames.Cancel();
        }
    }

    private void PresentCaptureFrame()
    {
        if (_finished) return;
        var timestamp = Stopwatch.GetTimestamp();
        using var damage = new Region(Rectangle.Empty);
        var repaint = _magnifierFramePending && PresentMagnifier(damage);
        (Rectangle Bounds, string Label, int Padding)? badge = null;

        if (CanPreviewTarget)
        {
            if (_hoverParentReadyAt != 0 && Environment.TickCount64 >= _hoverParentReadyAt)
            {
                _hoverParentReadyAt = 0;
                _hoverPreviewTarget = _hoverTarget;
                _hoverPreviewWindow = _nativeTarget.Window;
            }

            var motion = PlanHoverOutline(_hoverPreviewTarget, timestamp);
            var frame = motion.FrameAt(timestamp);
            var opening = Rectangle.Round(frame);
            var previous = Rectangle.Round(_hoverOutlineFrame);
            CommitHoverOutline(motion, frame, timestamp);
            if (opening != previous)
            {
                using var graphics = CreateGraphics();
                badge = LayoutSelectionBadge(graphics);
                using var outlineDamage = CreateHoverDamage(previous, opening, new Rectangle(Point.Empty, _virtual.Size),
                    _settings.CaptureBorderWidth + 2, _selectionSizeBadge, badge.Value.Bounds);
                damage.Union(outlineDamage);
                if (_magnifierFrame is { } magnifier) damage.Union(magnifier.Lens);
                repaint = true;
            }
        }

        if (repaint)
        {
            _paintingCaptureFrame = true;
            _frameBadge = badge;
            try
            {
                Invalidate(damage);
                Update();
            }
            finally
            {
                _frameBadge = null;
                _paintingCaptureFrame = false;
            }
        }

        var previousDeadline = _nextCaptureFrameAt == 0 ? timestamp : Math.Min(_nextCaptureFrameAt, timestamp);
        _nextCaptureFrameAt = CaptureFrameScheduler.NextFrame(previousDeadline, _captureFramePeriod, Stopwatch.GetTimestamp());
        ScheduleCaptureFrame();
    }

    private bool PresentMagnifier(Region damage)
    {
        _magnifierFramePending = false;
        var previous = _magnifierFrame;
        if (MagnifierVisible)
        {
            // Read the physical pointer once for this frame, even when a child HWND
            // received the mouse event or a newer move is still waiting in the queue.
            var point = Clamp(CursorToLocal());
            _magnifierPresentedPoint = point;
            _magnifierFrame = MagnifierLayout(point);
        }
        else
        {
            _magnifierPresentedPoint = null;
            _magnifierFrame = null;
        }

        if (previous is { } old) damage.Union(old.Bounds);
        if (_magnifierFrame is { } next) damage.Union(next.Bounds);
        return previous is not null || _magnifierFrame is not null;
    }

    private HoverOutlineMotion PlanHoverOutline(Rectangle target, long timestamp)
    {
        var window = _hoverPreviewWindow;
        if (_hoverOutline.Target == target && _hoverOutline.Window == window) return _hoverOutline;

        // Start each retarget at the last rendered geometry. A hit replaced
        // before this paint cannot change either end of the transition.
        var from = _hoverOutlineFrame;
        var tolerance = 0.4f * Ui;
        var close = Math.Abs(target.Left - from.Left) <= tolerance && Math.Abs(target.Top - from.Top) <= tolerance
            && Math.Abs(target.Right - from.Right) <= tolerance && Math.Abs(target.Bottom - from.Bottom) <= tolerance;
        if (target.IsEmpty || from.IsEmpty || close || !UiTransition.Enabled)
            return new HoverOutlineMotion(target, window, target, timestamp, timestamp);

        // Keep the initial step for ordinary hover and changes of layer.
        // During a sweep across elements, use the time since the displayed
        // frame. Cap that first step when painting was delayed.
        var continuingAcrossElements = !_hoverOutline.IsComplete(_hoverPresentedAt)
            && window == _hoverOutline.Window && !EnclosesTarget(target, _hoverOutline.Target)
            && !EnclosesTarget(_hoverOutline.Target, target);
        var firstStep = continuingAcrossElements
            ? Math.Clamp(timestamp - _hoverPresentedAt, 0, Stopwatch.Frequency * 24 / 1000)
            : Stopwatch.Frequency * HoverInitialStepMs / 1000;
        var started = timestamp - firstStep;
        var ends = started + Stopwatch.Frequency * HoverOutlineDurationMs / 1000;
        return new HoverOutlineMotion(target, window, from, started, ends);
    }

    private void CommitHoverOutline(HoverOutlineMotion motion, RectangleF frame, long timestamp)
    {
        _hoverOutline = motion;
        _hoverOutlineFrame = frame;
        _hoverPresentedAt = timestamp;
        if (motion.IsComplete(timestamp)) _hoverOutline = motion with { From = motion.Target };
    }

    private void ResetCaptureFrameSchedule()
    {
        _captureFrames.Cancel();
        _nextCaptureFrameAt = 0;
        if (_magnifierFramePending) _captureFrames.Schedule(Stopwatch.GetTimestamp());
    }

    private void ResetHoverPreview()
    {
        var dirty = HoverOutlineDirtyBounds(Rectangle.Empty);
        ResetCaptureFrameSchedule();
        _hoverPresentedAt = 0;
        _hoverParentReadyAt = 0;
        _hoverPreviewTarget = Rectangle.Empty;
        _hoverPreviewWindow = IntPtr.Zero;
        _hoverOutline = default;
        _hoverOutlineFrame = RectangleF.Empty;
        if (!dirty.IsEmpty) Invalidate(dirty);
    }

    private void ApplyTargetWheel()
    {
        // A wheel event can arrive before an accessibility provider has replied.
        // Keep it briefly for the current point, including at either end of the hierarchy.
        if (Environment.TickCount64 - _targetWheelTime > 750) _targetWheelSteps = 0;
        if (_targetWheelSteps == 0 || _hoverTarget.IsEmpty) return;
        var display = PointerDisplayBounds(_cursor);
        while (_targetWheelSteps != 0)
        {
            var parent = _targetWheelSteps > 0;
            if (parent && _hoverTarget == display)
            {
                _targetWheelSteps = 0;
                break;
            }

            // The monitor is a wheel-only endpoint. A straddling window may not fit
            // inside it, so remember the actual last target for the reverse step.
            var nearest = !parent && _hoverTarget == display ? _targetBeforeFullScreen : Rectangle.Empty;
            if (nearest.IsEmpty) nearest = AdjacentTarget(parent, display);
            if (nearest.IsEmpty && parent && display.Contains(_cursor))
            {
                _targetBeforeFullScreen = _hoverTarget;
                nearest = display;
            }
            if (nearest.IsEmpty) break;
            _targetWheelSteps += parent ? -1 : 1;
            _wheelTargetSelected = true;
            SetHoverTarget(nearest);
        }
    }

    private Rectangle AdjacentTarget(bool parent, Rectangle display)
    {
        var nearest = Rectangle.Empty;
        foreach (var screenTarget in _targetCandidates)
        {
            var candidate = LocalTarget(screenTarget);
            if (candidate == _hoverTarget || candidate == display || !candidate.Contains(_cursor)) continue;
            if (parent
                ? EnclosesTarget(candidate, _hoverTarget) && (nearest.IsEmpty || TargetArea(candidate) < TargetArea(nearest))
                : EnclosesTarget(_hoverTarget, candidate) && TargetArea(candidate) > TargetArea(nearest))
                nearest = candidate;
        }
        return nearest;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (_barVisible && _dragMode == 0 && _annotationDrag is null && _toolbarDrag is null
            && _bar.NumberEditor?.Wheel(e.Location, e.Delta) == true)
        {
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            return;
        }
        if (_settings.DisableCaptureWheel || _ocrMode || _recognitionBusy) return;
        if (!_finished && !_hasSelection && !IsPickingRegion && _targets is not null
            && !_showMagnifier && (ModifierKeys & Keys.Alt) == 0 && e.Delta != 0)
        {
            var previous = _cursor;
            _cursor = Clamp(e.Location);
            UpdateTarget();
            if (previous != _cursor)
            {
                UpdateCrosshair();
                RepaintCrosshair(previous);
            }
            if (!_hoverTarget.IsEmpty)
            {
                const int wheelDelta = 120;
                var direction = Math.Sign(e.Delta);
                if (direction != Math.Sign(_targetWheelSteps) || Environment.TickCount64 - _targetWheelTime > 750)
                    _targetWheelSteps = 0;
                if (direction != Math.Sign(_targetWheelRemainder) || Environment.TickCount64 - _targetWheelTime > 750)
                    _targetWheelRemainder = 0;
                _targetWheelTime = Environment.TickCount64;
                _targetWheelRemainder += e.Delta;
                _targetWheelSteps = Math.Clamp(_targetWheelSteps + _targetWheelRemainder / wheelDelta, -32, 32);
                _targetWheelRemainder %= wheelDelta;
                ApplyTargetWheel();
                return;
            }
        }
        if (MagnifierVisible)
        {
            _magnifierZoom = Math.Clamp(_magnifierZoom + Math.Sign(e.Delta), 2, 16);
            QueueMagnifierFrame();
        }
        else if (_bar.Tool == ToolKind.Text && _hasSelection) { _bar.FontSize = Math.Clamp(_bar.FontSize + Math.Sign(e.Delta), 4, 200); RestyleText(); Invalidate(); }
        base.OnMouseWheel(e);
    }
    protected override void OnDeactivate(EventArgs e)
    {
        _crosshair?.Hide();
        base.OnDeactivate(e);
        if (!_activatingOverPanel) CheckDeactivation();
    }
    private void CheckDeactivation()
    {
        if (_pinSource != null || _dockedCommandActive || !_settings.ExitCaptureOnDeactivate || _finished || _sizeEditorOpen || _colorPickerOpen || _saveDialogOpen) return;
        BeginInvoke(() =>
        {
            if (!IsDisposed && !_sizeEditorOpen && !_colorPickerOpen && !_saveDialogOpen && !ContainsFocus && !OwnedForms.Any(form => form.Visible) &&
                !_optionMenus.Any(menu => menu.Visible) && IsCompanionWindowActive?.Invoke() != true) Cancel();
        });
    }
    private void RestoreEditorFocus()
    {
        if (_ime is not null) _ime.Focus();
        else RestoreFocus();
    }

    private void TrackOptionMenu(ContextMenuStrip menu)
    {
        _optionMenus.Add(menu);
        menu.Disposed += (_, _) => _optionMenus.Remove(menu);
        menu.Closed += (_, _) =>
        {
            _optionMenus.Remove(menu);
            if (!IsDisposed && IsHandleCreated) BeginInvoke(() => { if (!IsDisposed) RestoreEditorFocus(); });
        };
    }

    private void ShowSizePicker() => AnnotationOptions.ShowSizePicker(this, _bar, TrackOptionMenu, RestyleText);
    private void ShowFontPicker() => AnnotationOptions.ShowFontPicker(this, _bar, TrackOptionMenu, RestyleText);

    private void ShowWidthPicker(string id)
    {
        var selected = _selectedAnnotation;
        var savedUndo = false;
        AnnotationOptions.ShowWidthPicker(this, _bar, id, TrackOptionMenu, value =>
        {
            if (selected is null || !ReferenceEquals(selected, _selectedAnnotation) || selected.Width == value * Ui) return;
            if (!savedUndo) { SaveUndo(); savedUndo = true; }
            selected.Width = value * Ui;
            InvalidateAnnotations();
        });
    }

    private void ShowArrowPicker() => AnnotationOptions.ShowArrowPicker(this, _bar, TrackOptionMenu,
        _screenshot, style => ChangeAnnotationStyle<ArrowShape>(arrow => arrow.Style != style, arrow => arrow.Style = style));

    private void UpdateHint()
    {
        var item = ToolbarHitTest(_cursor);
        var keys = _settings.Hints.Toolbar;
        var hint = AnnotationBar.Hint(item, _ocrMode, keys);
        if (OverToolbarHandle(_cursor)) hint = UiText.T("拖动截图工具栏");
        if (SelectionSizeHit(_cursor)) hint = UiText.T("自定义截屏区域");
        var plugin = PluginButtons.FirstOrDefault(p => p.Id == item);
        if (plugin.Id is not null) hint = plugin.Title;
        if (keys && item == "pin")
        {
            var binding = HotkeyDefinitions.Format(_settings.PinHotkey);
            hint = _settings.PinHotkey is Keys.None or (Keys.Control | Keys.T) ? UiText.T("贴图（Ctrl+T）") : Localization.LanguageService.Format("贴图（{0} / Ctrl+T）", binding);
        }
        if (_pinSource != null && item == "pin") hint = UiText.T(keys ? "更新原贴图（Ctrl+T）" : "更新原贴图");
        if (item != null && _bar.EnterActionLabel(item) is { } enterLabel)
            hint = keys ? $"{enterLabel} · Enter" : enterLabel;
        if (TranslationVisible && item == "translate") hint = UiText.T(keys ? "关闭截图翻译（Esc）" : "关闭截图翻译");
        if (_barVisible && _qrText is not null && _bar.MessageBounds.Contains(_cursor) && item != "resultcopy") hint = _qrText;
        if (_hoverHint == hint) return;
        _hoverHint = hint;
        _toolTip.SetToolTip(this, hint);
    }

    private void RestoreFocus()
    {
        if (IsDisposed || !IsHandleCreated || !Visible) return;

        Activate();
    }

    // --------------------------------------------------------------- helpers

    private Point AnnotationDragPoint(Point point, bool constrain)
    {
        if (!constrain || !DrawingRectangleOrEllipse) return point;

        return AnnotationGeometry.Square(_selection, _anchor, point);
    }

    private Point Clamp(Point p) => new(
        Math.Clamp(p.X, 0, _virtual.Width - 1),
        Math.Clamp(p.Y, 0, _virtual.Height - 1));

    private bool TryNudgePointer(Keys key)
    {
        if (_hasSelection || _finished || _sizeEditorOpen || _sizeBadgePressed) return false;
        var offset = key switch
        {
            Keys.W => new Point(0, -1),
            Keys.A => new Point(-1, 0),
            Keys.S => new Point(0, 1),
            Keys.D => new Point(1, 0),
            _ => Point.Empty
        };
        if (offset.IsEmpty) return false;

        var next = Win32.CursorPosition();
        next.Offset(offset);
        if (_virtual.Contains(next) && Screen.AllScreens.Any(screen => screen.Bounds.Contains(next))
            && Win32.SetCursorPos(next.X, next.Y))
            MovePointer(CursorToLocal());
        return true;
    }

    /// <summary>
    /// Physical cursor position relative to the overlay. Using GetCursorPos keeps
    /// the maths in device pixels regardless of the per-monitor DPI WinForms
    /// reports for this window.
    /// </summary>
    private Point CursorToLocal()
    {
        var p = Win32.CursorPosition();
        return new Point(p.X - _virtual.X, p.Y - _virtual.Y);
    }

    private static Rectangle Normalize(Point a, Point b)
    {
        var x = Math.Min(a.X, b.X);
        var y = Math.Min(a.Y, b.Y);
        return new Rectangle(x, y, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }

    private int HitAnchor(Point p)
    {
        if (_pluginPanel is not null || !_settings.CaptureAnchors && _bar.Tool != ToolKind.None) return -1;
        return AnnotationGeometry.NearestHandle(Anchors(_selection), p, SelectionHandleBounds, SelectionHandleSize / 2);
    }

    private void ResizeSelection(int anchor)
    {
        var dx = _cursor.X - _dragStartCursor.X;
        var dy = _cursor.Y - _dragStartCursor.Y;
        _selection = AspectRatios.Resize(SelectionLimits, _dragStartSelection,
            anchor, dx, dy, SelectionRatio, _settings.KeepSelectionAspectRatio || (ModifierKeys & Keys.Shift) != 0);
    }

    /// <summary>
    /// Repaints only what a selection change can touch (selection, badge, toolbar)
    /// instead of the whole 4K overlay.
    /// </summary>
    private void Repaint(Rectangle? previous = null)
    {
        QueueMagnifierFrame();
        if (!_hasSelection && previous is not { Width: > 0 })
        {
            Invalidate();
            return;
        }

        var region = _selection;

        if (previous is { Width: > 0 } old)
            region = Rectangle.Union(region, old);

        if (_barVisible)
            region = Rectangle.Union(region, _bar.Bounds);

        var margin = (int)Math.Round(120 * Ui);
        region.Inflate(margin, margin);

        Invalidate(Rectangle.Intersect(region, new Rectangle(Point.Empty, _virtual.Size)));
    }

    internal static Rectangle ShortcutHintBounds(Rectangle screen, float scale, Point pointer, Rectangle previous)
    {
        int Px(int value) => (int)Math.Round(value * scale);
        var margin = Px(20);
        var width = Math.Min(Px(600), screen.Width - 2 * margin);
        if (width <= 0 || screen.Height < Px(42)) return Rectangle.Empty;
        var left = new Rectangle(screen.Left + margin, screen.Bottom - Px(42), width, Px(28));

        // Always test the home position. A wider return zone prevents flicker at the edge.
        var gap = Px(previous.IsEmpty || previous == left ? 24 : 40);
        if (!screen.Contains(pointer) || !Rectangle.Inflate(left, gap, gap).Contains(pointer)) return left;

        var right = new Rectangle(screen.Right - margin - width, left.Y, width, left.Height);
        // On narrow displays the two bottom positions can overlap under the pointer.
        var clearance = Px(!previous.IsEmpty && previous.Y != left.Y ? 40 : 24);
        if (Rectangle.Inflate(right, clearance, clearance).Contains(pointer))
            right.Y = screen.Top + Px(14);
        return right;
    }

    private void UpdateShortcutHint()
    {
        var old = _shortcutHintBounds;
        var next = _settings.Hints.Capture && _pinSource == null && !HasVisibleSelection
            ? ShortcutHintBounds(_initialSizeViewport, Ui, _cursor, old)
            : Rectangle.Empty;
        if (old == next) return;
        _shortcutHintBounds = next;
        if (!old.IsEmpty) Invalidate(BadgePaintBounds(old));
        if (!next.IsEmpty) Invalidate(BadgePaintBounds(next));
    }

    private void RepaintCrosshair(Point previous)
    {
        if (!_settings.ShowCrosshair || _crosshair is not null) return;

        var w = Math.Max(2, (int)Math.Round(2 * Ui));

        Invalidate(new Rectangle(previous.X - w, 0, w * 2, _virtual.Height));
        Invalidate(new Rectangle(_cursor.X - w, 0, w * 2, _virtual.Height));
        Invalidate(new Rectangle(0, previous.Y - w, _virtual.Width, w * 2));
        Invalidate(new Rectangle(0, _cursor.Y - w, _virtual.Width, w * 2));
    }

    private bool ShowSelectionGuides => _settings.ShowCrosshair && !_finished && ContainsFocus
        && (!_hasSelection || _dragMode >= 3 || _showMagnifier);

    private void UpdateCrosshair()
    {
        if (_crosshair is null) return;
        if (ShowSelectionGuides) _crosshair.Move(_cursor);
        else _crosshair.Hide();
    }

    private void UpdateCursor()
    {
        UpdateShortcutHint();
        UpdateCrosshair();
        if (_toolbarDrag is not null || OverToolbarHandle(_cursor)) { Cursor = Cursors.SizeAll; return; }
        if (SelectionSizeHit(_cursor)) { Cursor = Cursors.Hand; return; }
        if (_recognitionBusy) { Cursor = ToolbarHitTest(_cursor) is not null ? Cursors.Hand : Cursors.AppStarting; return; }
        if (_ocrMode)
        {
            Cursor = ToolbarContains(_cursor) ? Cursors.Hand
                : _ocrDocument?.HitTest(new PointF(_cursor.X - _ocrCrop.X, _cursor.Y - _ocrCrop.Y), tolerance: 16 * Ui) >= 0
                    ? Cursors.IBeam : Cursors.Default;
            return;
        }
        if (_hasSelection && ToolbarContains(_cursor))
        {
            Cursor = ToolbarHitTest(_cursor) == "stepstart" ? Cursors.IBeam : Cursors.Hand;
            return;
        }

        if (_hasSelection)
        {
            var index = HitAnchor(_cursor);
            if (index >= 0)
            {
                Cursor = AnnotationGeometry.ResizeCursor(index);
                return;
            }
            if (SetAnnotationCursor(_cursor)) return;
            if (_bar.MarkingText && _selection.Contains(_cursor))
            {
                Cursor = _bar.TextMarker.CursorAt(_cursor, 4 * Ui);
                return;
            }
            var hitText = HitText(_cursor);
            if (_ime is not null || (_bar.Tool == ToolKind.Text || _activeText is not null) && hitText is not null
                || _bar.Tool == ToolKind.Text && _selection.Contains(_cursor))
            {
                SetTextCursor(hitText);
                return;
            }
            if (_bar.Tool != ToolKind.None && _selection.Contains(_cursor))
            {
                Cursor = Cursors.Cross;
                return;
            }

            if (_selection.Contains(_cursor))
            {
                Cursor = Cursors.SizeAll;
                return;
            }
        }

        Cursor = Cursors.Cross;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        UpdateHandleHover(false);
        UpdateToolbarPointer(null, null);
        _crosshair?.Hide(); base.OnMouseLeave(e);
    }
    protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (_crosshair is not null) UpdateCursor(); }
    internal readonly record struct MagnifierFrame(Rectangle Source, Rectangle Lens, Rectangle Cell,
        Rectangle Label, string Info, Color Sample)
    {
        internal Rectangle Bounds => Rectangle.Inflate(Rectangle.Union(Lens, Label), 3, 3);
    }

    private const TextFormatFlags MagnifierTextFlags = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
    private int MagnifierPad => Math.Max(4, (int)Math.Round(8 * Ui));

    private MagnifierFrame MagnifierLayout(Point point)
    {
        var zoom = Zoom;
        var screen = PointerDisplayBounds(point);
        if (screen.IsEmpty) screen = new Rectangle(Point.Empty, _virtual.Size);
        int Px(int value) => (int)Math.Round(value * Ui);

        var sample = _screenshot.GetPixel(point.X, point.Y);
        var info = $"{CoordinateText(point)}\n{ColorValue(sample)}";
        if (_settings.Hints.Magnifier)
        {
            info += UiText.T("\nC 复制颜色 · Shift 切换 RGB / HEX");
            if (_settings.CopyCoordinatesHotkey != Keys.None)
                info += Localization.LanguageService.Format("\n{0} 复制坐标", HotkeyDefinitions.Format(_settings.CopyCoordinatesHotkey));
        }
        var pad = MagnifierPad;
        var textWidth = Math.Max(1, Math.Min(Px(360), screen.Width) - pad * 5);
        var text = TextRenderer.MeasureText(info, _magnifierFont, new Size(textWidth, int.MaxValue), MagnifierTextFlags);
        var panelHeight = Math.Min(Math.Max(pad * 2, text.Height) + pad * 2, screen.Height);
        var between = Px(5);
        var maximumLens = Math.Min(screen.Width, screen.Height - panelHeight - between);
        var sourceSize = Math.Max(1, Math.Min(Px(MagnifierSize), maximumLens) / zoom);
        if (sourceSize % 2 == 0) sourceSize--;
        var size = sourceSize * zoom;
        var source = new Rectangle(point.X - sourceSize / 2, point.Y - sourceSize / 2, sourceSize, sourceSize);
        var panelWidth = Math.Min(screen.Width, Math.Max(size, text.Width + pad * 5));
        var groupHeight = size + between + panelHeight;
        var gap = Px(24);
        var x = point.X + gap;
        var y = point.Y + gap;
        if (x + panelWidth > screen.Right) x = point.X - gap - panelWidth;
        if (y + groupHeight > screen.Bottom) y = point.Y - gap - groupHeight;
        x = Math.Clamp(x, screen.Left, Math.Max(screen.Left, screen.Right - panelWidth));
        y = Math.Clamp(y, screen.Top, Math.Max(screen.Top, screen.Bottom - groupHeight));
        var box = new Rectangle(x, y, size, size);
        var cell = new Rectangle(x + sourceSize / 2 * zoom, y + sourceSize / 2 * zoom, zoom, zoom);
        var label = new Rectangle(x, box.Bottom + between, panelWidth, panelHeight);
        return new MagnifierFrame(source, box, cell, label, info, sample);
    }
}
