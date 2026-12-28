namespace SnipLite.Plugins;

/// <summary>Fixed preview controls. The selection stays in source pixels at every zoom.</summary>
internal sealed class CropToolbar : Panel
{
    internal const int Free = 0, Original = 1, Custom = 2, Pixels = 3;
    private static Size[] Presets => AspectRatios.Presets;
    private readonly string[] _choices = [UiText.T("自由裁剪"), UiText.T("原图比例"), UiText.T("自定义比例"), UiText.T("像素尺寸"),
        .. Presets.Select(p => $"{p.Width} : {p.Height}")];
    private readonly Button _mode;
    private readonly TextBox _width = Input("宽度"), _height = Input("高度");
    private readonly FluentInputFrame _widthFrame, _heightFrame;
    private readonly Label _separator = new() { TextAlign = ContentAlignment.MiddleCenter };
    private readonly Label _size = new() { TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly FluentToolbarButton _swap = new() { IconId = "swap", AccessibleName = UiText.T("交换宽高") };
    private readonly FluentToolbarButton _reset = new() { IconId = "image-reset", AccessibleName = UiText.T("重置裁剪框") };
    private readonly FluentButton _apply = new() { Name = "apply-crop", Text = UiText.T("应用裁剪"), AccentAction = true };
    private readonly FluentButton _cancel = new() { Text = UiText.T("取消") };
    private readonly ToolTip _tips = new();
    private int _index;
    private bool _updating;
    private bool _valid = true;
    private Size _custom = new(16, 9);
    private CropSelection? _selection;
    internal CropSelection? Selection => _selection;
    internal bool EditingNumber => _width.ContainsFocus || _height.ContainsFocus;
    internal bool CanApply => _valid && _selection is { Changed: true };
    internal bool Valid => _selection is null || _valid;
    internal event Action? Changed;
    internal event Action? FrameRequested;
    internal event Action? Apply;
    internal event Action? Cancel;

    private static TextBox Input(string label) => new()
    {
        Name = label == "宽度" ? "crop-width" : "crop-height", AccessibleName = UiText.T(label), TextAlign = HorizontalAlignment.Center, MaxLength = 8
    };

    internal CropToolbar()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Visible = false;
        Dock = DockStyle.Top;
        _mode = FluentChooser.Create(_choices, () => _index, Choose, nativeLanguages: true);
        _widthFrame = new FluentInputFrame(_width);
        _heightFrame = new FluentInputFrame(_height);
        Controls.AddRange([_mode, _widthFrame, _separator, _heightFrame, _swap, _reset, _size, _cancel, _apply]);
        _tips.SetToolTip(_swap, _swap.AccessibleName);
        _tips.SetToolTip(_reset, _reset.AccessibleName);
        UpdateShortcutHints(true);
        _apply.Click += (_, _) => Apply?.Invoke();
        _cancel.Click += (_, _) => Cancel?.Invoke();
        _reset.Click += (_, _) =>
        {
            if (_selection is not { } crop) return;
            Begin(crop.Image);
            FrameRequested?.Invoke();
        };
        _swap.Click += (_, _) => Swap();
        _width.TextChanged += (_, _) => ReadInputs();
        _height.TextChanged += (_, _) => ReadInputs();
        _apply.EnabledChanged += (_, _) => Style();
        AppTheme.Changed += Style;
        Style();
    }

    private void Style()
    {
        var theme = AppTheme.Current;
        _apply.BackColor = _apply.Enabled ? theme.Accent : theme.Field;
        _apply.ForeColor = theme.OnAccent;
        _apply.FlatAppearance.MouseOverBackColor = theme.AccentHover;
        _apply.FlatAppearance.MouseDownBackColor = theme.AccentPressed;
        _size.ForeColor = _valid ? theme.Text : theme.ErrorText;
    }

    internal void UpdateShortcutHints(bool enabled)
    {
        _tips.SetToolTip(_apply, enabled ? $"{_apply.Text} (Enter)" : _apply.Text);
        _tips.SetToolTip(_cancel, enabled ? $"{_cancel.Text} (Esc)" : _cancel.Text);
    }

    internal void Begin(Rectangle bounds)
    {
        _selection = new CropSelection(bounds);
        Choose(Free);
        Visible = true;
    }

    internal void End()
    {
        _selection = null;
        Visible = false;
    }

    internal void Choose(int index)
    {
        if (_selection is not { } crop) return;
        _index = index;
        _mode.Text = _choices[index];
        _valid = true;
        var ratio = index switch
        {
            Free or Pixels => Size.Empty,
            Original => crop.Image.Size,
            Custom => _custom,
            _ => Presets[index - 4]
        };
        crop.SetRatio(ratio);
        var fields = index is Custom or Pixels;
        _widthFrame.Visible = _heightFrame.Visible = _separator.Visible = fields;
        _separator.Text = index == Pixels ? "×" : ":";
        if (index == Custom) WriteInputs(_custom);
        UpdateSelection();
        PerformLayout();
        if (index != Free) FrameRequested?.Invoke();
    }

    private void WriteInputs(Size size)
    {
        _updating = true;
        _width.Text = size.Width.ToString();
        _height.Text = size.Height.ToString();
        _updating = false;
    }

    private void ReadInputs()
    {
        if (_updating || _selection is not { } crop) return;
        var size = new Size(int.TryParse(_width.Text, out var w) ? w : 0, int.TryParse(_height.Text, out var h) ? h : 0);
        _valid = size.Width > 0 && size.Height > 0 && (_index == Custom ||
            (size.Width <= crop.Image.Width && size.Height <= crop.Image.Height));
        if (_valid)
        {
            if (_index == Custom) crop.SetRatio(_custom = size);
            else crop.SetSize(size);
        }
        UpdateSelection(fromInput: true);
        if (_valid) FrameRequested?.Invoke();
    }

    private void Swap()
    {
        if (_selection is not { } crop) return;
        var size = _index == Pixels ? crop.Bounds.Size : crop.Ratio;
        var reverse = new Size(size.Height, size.Width);
        if (_index == Pixels && (reverse.Width > crop.Image.Width || reverse.Height > crop.Image.Height)) return;
        if (_index == Pixels)
        {
            WriteInputs(reverse);
            ReadInputs();
            return;
        }
        var preset = Array.IndexOf(Presets, reverse);
        if (preset < 0 || _index == Custom) { _custom = reverse; Choose(Custom); }
        else Choose(preset + 4);
    }

    internal void UpdateSelection(bool fromInput = false)
    {
        if (_selection is not { } crop) return;
        if (!fromInput && _index == Pixels) { _valid = true; WriteInputs(crop.Bounds.Size); }
        _swap.Enabled = _index != Free && (_index != Pixels ||
            (crop.Bounds.Height <= crop.Image.Width && crop.Bounds.Width <= crop.Image.Height));
        _apply.Enabled = CanApply;
        _size.Text = _valid
            ? $"{crop.Image.Width} × {crop.Image.Height}  →  {crop.Bounds.Width} × {crop.Bounds.Height} px"
            : UiText.T("宽高无效或超出图片范围");
        _size.ForeColor = _valid ? AppTheme.Current.Text : AppTheme.Current.ErrorText;
        Changed?.Invoke();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_mode is null || _selection is null || Width < 1) return;
        int Px(int n) => (int)Math.Round(n * DeviceDpi / 96f);
        var gap = Px(6);
        var button = Math.Max(Px(32), Font.Height + Px(10));
        var row = button + gap * 2;
        var x = Px(8);
        void Place(Control c, int w)
        {
            c.SetBounds(x, gap, w, button);
            x += w + gap;
        }
        Place(_mode, Math.Clamp(TextRenderer.MeasureText(_mode.Text, Font).Width + Px(40), Px(118), Px(174)));
        if (_index is Custom or Pixels)
        {
            Place(_widthFrame, Px(76));
            Place(_separator, Px(10));
            Place(_heightFrame, Px(76));
        }
        Place(_swap, button);
        Place(_reset, button);
        int ButtonWidth(Button b) => Math.Max(Px(68), TextRenderer.MeasureText(b.Text, Font).Width + Px(22));
        var applyWidth = ButtonWidth(_apply);
        var cancelWidth = ButtonWidth(_cancel);
        var right = Width - Px(8) - applyWidth;
        var actions = right - gap - cancelWidth;
        var wrap = actions - x < Px(230);
        var y = gap + (wrap ? row - gap : 0);
        _apply.SetBounds(right, y, applyWidth, button);
        _cancel.SetBounds(actions, y, cancelWidth, button);
        var left = wrap ? Px(10) : x + gap;
        _size.SetBounds(left, y, Math.Max(1, actions - gap - left), button);
        Height = y + button + gap;
    }

    protected override void OnPaint(PaintEventArgs e) => FluentDrawing.DockedRow(e.Graphics, ClientRectangle);

    protected override void Dispose(bool disposing)
    {
        if (disposing) { AppTheme.Changed -= Style; _tips.Dispose(); }
        base.Dispose(disposing);
    }
}
