using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using SnipLite.Plugin.Abstractions;

namespace SnipLite.Plugins;

internal sealed partial class PluginImagePreview : FluentWindow
{
    private readonly string _previewTitle = PluginUi.Text("Image preview", "图像预览", "影像預覽");
    private readonly PluginImage _input;
    private readonly AppSettings _settings;
    private readonly ITranslationProvider? _translationProvider;
    private readonly ZoomImageViewport _viewport = new() { Dock = DockStyle.Fill };
    private readonly ToolStrip _tools = new()
    {
        Dock = DockStyle.Top,
        GripStyle = ToolStripGripStyle.Hidden,
        ShowItemToolTips = true,
        Renderer = new PreviewRenderer(),
        CanOverflow = true
    };
    private readonly Stack<EditState> _undo = new();
    private readonly Stack<EditState> _redo = new();
    private readonly List<Shape> _shapes = [];
    private readonly PreviewToolbar _toolbar = new() { Dock = DockStyle.Top };
    private AnnotationBar Bar => _toolbar.Bar;
    private readonly Action<PluginImage, bool> _publish;
    private Rectangle _retained;
    private readonly ContextMenuStrip _imageMenu;
    private readonly Font _interfaceFont;
    private Bitmap? _cropped;
    private bool _shown;

    private Bitmap Current => _cropped ?? _input.Image;

    public PluginImagePreview(PluginImage input, AppSettings settings, Action<PluginImage, bool> publish,
        IPluginHost host, string? fileName = null, ITranslationProvider? translationProvider = null)
    {
        _input = input;
        _settings = settings;
        _translationProvider = translationProvider;
        _publish = publish;
        if (fileName is not null) _previewTitle = fileName;
        Bar.Accent = settings.Accent;
        Bar.Typography = InterfaceTypography.FromSettings(settings);
        _tools.OverflowButton.AccessibleName = _tools.OverflowButton.ToolTipText =
            PluginUi.Text("More", "更多", "更多");
        _retained = new Rectangle(Point.Empty, input.Image.Size);
        AutoScaleMode = AutoScaleMode.None;
        _interfaceFont = settings.CreateInterfaceFont();
        Font = _interfaceFont;
        ClientSize = new Size(900, 720);
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        KeyPreview = true;
        _ = new StepNumberEditor(_toolbar, Bar, () => _selected as StepShape, () => Record(), RefreshEditor);

        void AddButton(string icon, string text, Action action)
        {
            var button = new PreviewButton(icon, Bar)
            {
                Name = icon,
                Text = text,
                AccessibleName = text,
                ToolTipText = text,
                DisplayStyle = ToolStripItemDisplayStyle.Image
            };
            button.Click += (_, _) => RunAction(action);
            _tools.Items.Add(button);
        }

        var cropLabel = UiText.T("裁剪");
        AddButton("copy", PluginUi.Text("Copy (Ctrl+C)", "复制（Ctrl+C）", "複製（Ctrl+C）"), () => Publish(false));
        AddButton("save", PluginUi.Text("Save… (Ctrl+S)", "保存…（Ctrl+S）", "儲存…（Ctrl+S）"),
            () =>
            {
                using var image = Composite();
                Services.SaveImageAs(this, image, settings);
            });
        _tools.Items.Add(new ToolStripSeparator());
        AddButton("fit-width", PluginUi.Text("Fit width", "适应宽度", "適應寬度"), () => _viewport.Fit(ImageFitMode.Width));
        AddButton("fit-image", PluginUi.Text("Fit image", "适应窗口", "適應視窗"), () => _viewport.Fit(ImageFitMode.Image));
        AddButton("actual", PluginUi.Text("Actual size (Ctrl+0)", "原尺寸（Ctrl+0）", "原尺寸（Ctrl+0）"), () => _viewport.SetZoom(1));
        AddButton("zoom-out", PluginUi.Text("Zoom out", "缩小", "縮小"), () => _viewport.SetZoom(_viewport.Zoom / 1.2));
        AddButton("zoom-in", PluginUi.Text("Zoom in", "放大", "放大"), () => _viewport.SetZoom(_viewport.Zoom * 1.2));
        _tools.Items.Add(new ToolStripSeparator());
        AddButton("crop", cropLabel, ToggleCrop);
        AddButton("image-reset", PluginUi.Text("Restore original", "恢复原图", "還原原圖"),
            () => ApplyEdit(new Rectangle(Point.Empty, input.Image.Size), []));

        var fixedCount = _tools.Items.Count;
        var desktop = host as PluginHostServices;
        void BuildCommands()
        {
            Bar.PluginButtons = desktop?.ImageButtons ?? [];
            Bar.ButtonOrder = settings.ToolbarButtonOrder;
            var previousGroup = -1;
            foreach (var id in Bar.OrderedButtons())
            {
                if (id is "copy" or "save" or "close") continue;
                var group = AnnotationBar.ButtonGroup(id);
                if (group != previousGroup) _tools.Items.Add(new ToolStripSeparator());
                var plugin = Bar.PluginButtons.FirstOrDefault(button => button.Id == id);
                if (plugin.Id != null && desktop != null)
                    AddButton(id, plugin.Title, () => _ = desktop.ExecuteImageCommandAsync(id, () => new(Composite(), _input.SourceBounds)));
                else
                    AddButton(id, id == "translate" ? UiText.T("图片翻译") : AnnotationBar.Hint(id, false), () => EditCommand(id));
                previousGroup = group;
            }
        }
        BuildCommands();
        UpdateShortcutHints();

        _cropScroll.Tick += (_, _) => ScrollCrop();
        _cropPanel.Changed += _viewport.Invalidate;
        _cropPanel.FrameRequested += FrameCrop;
        _cropPanel.Apply += () => RunAction(Crop);
        _cropPanel.Cancel += ToggleCrop;

        _imageMenu = SnipMenu.Create(settings.CreateInterfaceFont());
        _imageMenu.Items.Add(SnipMenu.Item(PluginUi.Text("Pin", "贴图", "釘選"), () => RunAction(() => Publish(true)), iconId: "pin"));
        _imageMenu.Items.Add(SnipMenu.Item(cropLabel, () => RunAction(ToggleCrop), iconId: "crop"));
        _toolbar.Command += id => RunAction(() => EditCommand(id));
        _viewport.BeginEdit = BeginEdit;
        _viewport.MouseMove += (_, e) => MoveEdit(e.Location);
        _viewport.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) EndEdit(e.Location); };
        _viewport.MouseCaptureChanged += (_, _) => { if (!_viewport.Capture) CancelGesture(); };
        _viewport.DrawOverlay += (graphics, bounds, clip) =>
        {
            DrawOverlay(graphics, bounds, clip);
            DrawCrop(graphics, bounds);
            Bar.SizePreview.Draw(graphics, _viewport, Bar, Rectangle.Intersect(bounds, _viewport.ClientRectangle),
                1, bounds.Width / (float)_retained.Width, bounds.Height / (float)_retained.Height);
        };
        _viewport.ViewChanged += PositionText;
        _viewport.Scroll += (_, _) => PositionText();
        _viewport.ContextMenuStrip = _imageMenu;
        Controls.Add(_viewport);
        Controls.Add(_cropPanel);
        Controls.Add(_toolbar);
        Controls.Add(_tools);
        _viewport.ViewChanged += UpdateZoomButtons;
        host.StyleWindow(this);
        _viewport.AccessibleName = _previewTitle;
        UpdateDocument();
        _viewport.SetImage(Current);
        ApplyDpiLayout(InitialWorkArea);

        if (desktop != null)
        {
            void RefreshCommands()
            {
                _tools.SuspendLayout();
                try
                {
                    while (_tools.Items.Count > fixedCount)
                    {
                        var item = _tools.Items[fixedCount];
                        _tools.Items.RemoveAt(fixedCount);
                        item.Dispose();
                    }
                    BuildCommands();
                    UpdateShortcutHints();
                    RefreshEditor();
                }
                finally { _tools.ResumeLayout(); }
            }
            desktop.ImageButtonsChanged += RefreshCommands;
            desktop.ShortcutHintsChanged += UpdateShortcutHints;
            Disposed += (_, _) =>
            {
                desktop.ImageButtonsChanged -= RefreshCommands;
                desktop.ShortcutHintsChanged -= UpdateShortcutHints;
            };
        }
    }

    private void Publish(bool pin)
    {
        using var image = new PluginImage(Composite(), _input.SourceBounds);
        _publish(image, pin);
    }

    private void RunAction(Action action)
    {
        try
        {
            Bar.NumberEditor?.Finish();
            CommitText();
            action();
        }
        catch (Exception ex)
        {
            AppLog.Write("Image preview action failed.", ex);
            if (!IsDisposed) MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private int Px(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    private static Size FitSize(Size requested, Size available, Size minimum = default) => new(
        Math.Clamp(requested.Width, minimum.Width, available.Width),
        Math.Clamp(requested.Height, minimum.Height, available.Height));

    internal static Rectangle PreviewBounds(Rectangle work, Size requested, Point? location = null, Size minimum = default)
    {
        var size = FitSize(requested, work.Size, minimum);
        var x = location?.X ?? work.Left + (work.Width - size.Width) / 2;
        var y = location?.Y ?? work.Top + (work.Height - size.Height) / 2;
        return new Rectangle(Math.Clamp(x, work.Left, work.Right - size.Width),
            Math.Clamp(y, work.Top, work.Bottom - size.Height), size.Width, size.Height);
    }

    private Rectangle InitialWorkArea => (_input.SourceBounds is { Width: > 0, Height: > 0 } source
        ? Screen.FromRectangle(source) : Screen.FromPoint(Cursor.Position)).WorkingArea;

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (_shown || IsDisposed) return;
        var work = StartPosition == FormStartPosition.Manual ? Screen.FromRectangle(Bounds).WorkingArea : InitialWorkArea;
        ApplyDpiLayout(work);
        var outerSize = SizeFromClientSize(new Size(Px(900), Px(720)));
        var initial = PreviewBounds(work, outerSize);
        if (StartPosition == FormStartPosition.Manual) Size = initial.Size;
        else Bounds = initial;
    }

    protected override void OnShown(EventArgs e)
    {
        _shown = true;
        base.OnShown(e);
        Refresh();
        Activate();
        SetForegroundWindow(Handle);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        _viewport.SpaceHeld = false;
        if (_shown) TopMost = false;
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        var work = Screen.FromRectangle(e.SuggestedRectangle).WorkingArea;
        ApplyDpiLayout(work);
        if (WindowState != FormWindowState.Normal) return;
        var suggested = e.SuggestedRectangle;
        Bounds = PreviewBounds(work, suggested.Size, suggested.Location, MinimumSize);
    }

    private void ApplyDpiLayout(Rectangle work)
    {
        MinimumSize = FitSize(new Size(Px(550), Px(360)), work.Size);
        _tools.Padding = new Padding(Px(4), Px(2), Px(4), Px(2));
        _tools.PerformLayout();
        _cropPanel.PerformLayout();
    }

    private void UpdateZoomButtons()
    {
        _tools.Items["zoom-in"]!.Enabled = _viewport.Zoom < ZoomImageViewport.MaxZoom - .00001;
        _tools.Items["zoom-out"]!.Enabled = _viewport.Zoom > ZoomImageViewport.MinZoom + .00001;
    }

    private void UpdateDocument()
    {
        RefreshEditor();
        Text = $"{_previewTitle} — {Current.Width} × {Current.Height}";
    }

    private EditState Snapshot() => EditState.Capture(_retained, _shapes, Bar.Steps.Next);

    private void Record(EditState? previous = null)
    {
        ClearRecognitionResults();
        _overlayKey = null;
        _undo.Push(previous ?? Snapshot());
        _redo.Clear();
    }

    private void Restore(Stack<EditState> from, Stack<EditState> to)
    {
        if (from.TryPeek(out var state)) ApplyEdit(state.Selection, state.Shapes, from, to);
    }

    private void ApplyEdit(Rectangle bounds, List<Shape> shapes, Stack<EditState>? from = null, Stack<EditState>? to = null)
    {
        // Allocate before changing history. A failed crop must leave the current document usable.
        var changed = bounds != _retained;
        var next = changed && bounds.Size != _input.Image.Size ? _input.Image.Clone(bounds, PixelFormat.Format32bppArgb) : null;
        // A translation is anchored to the retained bitmap, independent of annotation history.
        if (changed) CloseTranslation();
        if (from is null) Record();
        else
        {
            ClearRecognitionResults();
            to!.Push(Snapshot());
            Bar.Steps.Next = from.Pop().NextStep;
        }
        _selected = null;
        if (!ReferenceEquals(_shapes, shapes))
        {
            if (from is null) Bar.Steps.Next = StepNumbering.Min;
            _overlayKey = null;
            _shapes.Clear();
            _shapes.AddRange(shapes);
        }
        if (changed)
        {
            _retained = bounds;
            _viewport.ClearImage();
            _cropped?.Dispose();
            _cropped = next;
            _viewport.SetImage(Current);
            RefreshTextMarker();
        }
        EndCrop(applied: true);
        UpdateDocument();
    }

    private void UpdateShortcutHints()
    {
        var hints = _settings.Hints;
        foreach (var button in _tools.Items.OfType<PreviewButton>())
        {
            var label = button.Name switch
            {
                "copy" => "复制", "save" => "另存为…", "actual" => "原始大小",
                _ => AnnotationBar.PlainToolLabel(button.Name)
            };
            if (label != null) button.Text = button.ToolTipText = hints.Toolbar ? button.AccessibleName : UiText.T(label);
        }
        _cropPanel.UpdateShortcutHints(hints.Toolbar);
        _toolbar.ShowRecognitionHints = hints.Recognition;
        _toolbar.ShowToolbarHints = hints.Toolbar;
        _translation?.Panel.UpdateShortcutHints(hints.Recognition);
        UpdateRecognitionTips();
        _toolbar.RefreshBar();
    }

    private void UpdateRecognitionTips()
    {
        var keys = _settings.Hints.Toolbar;
        var translation = _tools.Items["translate"]!;
        translation.AccessibleName = UiText.T(Bar.TranslationMode ? "关闭截图翻译（Esc）" : "图片翻译");
        translation.ToolTipText = Bar.TranslationMode && !keys ? UiText.T("关闭截图翻译") : translation.AccessibleName;
        var ocr = _tools.Items["ocr"]!;
        ocr.AccessibleName = AnnotationBar.Hint("ocr", Bar.OcrMode);
        ocr.ToolTipText = keys ? ocr.AccessibleName : AnnotationBar.Hint("ocr", Bar.OcrMode, false);
    }

    private void RefreshEditor()
    {
        Bar.CanUndo = _undo.Count > 0;
        Bar.CanRedo = _redo.Count > 0;
        _tools.Items["image-reset"]!.Enabled = _cropped is not null || _shapes.Count > 0;
        _tools.Items["undo"]!.Enabled = Bar.CanUndo;
        _tools.Items["redo"]!.Enabled = Bar.CanRedo;
        foreach (var button in _tools.Items.OfType<PreviewButton>())
            button.Checked = button.Name == "crop" ? _cropPanel.Visible : Bar.ItemSelected(button.Name!);
        UpdateRecognitionTips();
        _toolbar.RefreshBar();
        _viewport.Invalidate();
    }

    internal event Action? ScreenshotRequested;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // RegisterHotKey normally consumes this key. Also accept it if delivered to the viewer.
        if (_settings.HotkeysEnabled && keyData != Keys.None && HotkeyDefinitions.WithWindowsKey(keyData) == _settings.CaptureHotkey &&
            ScreenshotRequested is { } request)
        {
            request();
            return true;
        }
        if (Bar.NumberEditor?.Editing == true) return base.ProcessCmdKey(ref msg, keyData);
        if (keyData == Keys.Escape && _translation?.Panel.CollapseComparison() == true) return true;
        if (HandleCropKey(keyData)) return true;
        if (_cropPanel.EditingNumber && keyData != (Keys.Control | Keys.S)) return base.ProcessCmdKey(ref msg, keyData);
        if (HandleEditKey(keyData)) return true;
        if (_textBox is not null) return base.ProcessCmdKey(ref msg, keyData);
        switch (keyData)
        {
            case Keys.Escape:
                Close();
                return true;
            case Keys.Control | Keys.C:
                _tools.Items["copy"]!.PerformClick();
                return true;
            case Keys.Control | Keys.S:
                _tools.Items["save"]!.PerformClick();
                return true;
            case Keys.Control | Keys.D0:
            case Keys.Control | Keys.NumPad0:
                _viewport.SetZoom(1);
                return true;
        }

        if (!_cropPanel.EditingNumber)
        {
            var key = keyData & Keys.KeyCode;
            if ((key is Keys.Add or Keys.Oemplus or Keys.Subtract or Keys.OemMinus) &&
                (keyData & Keys.Modifiers) is Keys.None or Keys.Control or Keys.Shift)
            {
                _viewport.SetZoom(_viewport.Zoom * (key is Keys.Add or Keys.Oemplus ? 1.2 : 1 / 1.2));
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cropScroll.Dispose();
            _translation?.Close();
            _recognition?.Cancel();
            Bar.TextMarker.Clear();
            CloseText();
            _measure.Dispose();
            _overlay?.Dispose();
            _workingLayer?.Dispose();
            _viewport.ClearImage();
            _cropped?.Dispose();
            _cropped = null;
            _imageMenu.Dispose();
        }
        base.Dispose(disposing);
        if (disposing) _interfaceFont.Dispose();
    }

    private sealed class PreviewRenderer : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) =>
            e.Graphics.Clear(e.ToolStrip is ToolStripDropDown ? AppTheme.Current.Card : AppTheme.Current.Window);

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is not ToolStripDropDown) return;
            using var pen = new Pen(AppTheme.Current.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            if (!e.Vertical) return;
            var x = e.Item.Width / 2;
            var inset = e.Item.Height / 4;
            using var pen = new Pen(AppTheme.Current.Border);
            e.Graphics.DrawLine(pen, x, inset, x, e.Item.Height - inset);
        }

        protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var scale = (e.ToolStrip?.DeviceDpi ?? 96) / 96f;
            var bounds = new Rectangle(Point.Empty, e.Item.Size);
            FluentDrawing.ToolbarButton(e.Graphics, bounds, scale, false, e.Item.Selected, e.Item.Pressed);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(AppTheme.Current.Text);
            for (var i = -1; i <= 1; i++)
                e.Graphics.FillEllipse(brush, bounds.Width / 2f - 1.5f * scale,
                    bounds.Height / 2f + (i * 5 - 1.5f) * scale, 3 * scale, 3 * scale);
        }
    }

    private sealed class PreviewButton(string icon, AnnotationBar bar) : ToolStripButton
    {
        private int Px(int value) => (int)Math.Round(value * (Owner?.DeviceDpi ?? 96) / 96f);

        public override Size GetPreferredSize(Size constrainingSize) => new(Px(AnnotationBar.RowButtonSize), Px(AnnotationBar.RowButtonSize));

        protected override void OnPaint(PaintEventArgs e)
        {
            var bounds = new Rectangle(Point.Empty, Size);
            var scale = (Owner?.DeviceDpi ?? 96) / 96f;
            var theme = AppTheme.Current;
            FluentDrawing.ToolbarButton(e.Graphics, bounds, scale, Checked, Selected && Enabled, Pressed);
            var color = !Enabled ? theme.Disabled : theme.HighContrast && (Selected || Checked)
                ? theme.OnAccent : Checked ? AppTheme.SelectedIcon(bar.Accent) : theme.Text;
            var plugin = bar.PluginButtons.FirstOrDefault(button => button.Id == icon);
            FluentIcons.DrawToolbarIcon(e.Graphics, plugin.Id != null ? "plugin" : icon, bounds, scale, color, plugin.Icon);
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint window);

}
