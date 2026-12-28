using System.Drawing.Drawing2D;

namespace SnipLite;

/// <summary>Keeps native text editing and number validation inside a shared Fluent field.</summary>
internal sealed class FluentInputFrame : UserControl
{
    private readonly Control _editor;
    private readonly Panel _clip = new();
    private readonly NumericUpDown? _number;
    private bool _hover;
    private int _hoverStep;

    public FluentInputFrame(Control editor)
    {
        var editorWidth = editor.Width;
        _editor = editor;
        _number = editor as NumericUpDown;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        TabStop = false;
        AccessibleName = editor.AccessibleName;
        Size = new Size(editorWidth, (int)Math.Round(32 * editor.DeviceDpi / 96f));
        if (editor is TextBoxBase text) text.BorderStyle = BorderStyle.None;
        if (_number is not null) _number.BorderStyle = BorderStyle.None;
        Controls.Add(_clip);
        _clip.Controls.Add(editor);
        editor.Margin = Padding.Empty;
        editor.Enter += EditorStateChanged;
        editor.Leave += EditorStateChanged;
        editor.MouseEnter += EditorMouseEnter;
        editor.MouseLeave += EditorMouseLeave;
        editor.FontChanged += EditorFontChanged;
        if (_number is not null) _number.ValueChanged += EditorStateChanged;
        PerformLayout();
    }

    private void EditorStateChanged(object? sender, EventArgs e) => Invalidate();
    private void EditorMouseEnter(object? sender, EventArgs e) { _hover = true; Invalidate(); }
    private void EditorMouseLeave(object? sender, EventArgs e) { _hover = false; Invalidate(); }
    private void EditorFontChanged(object? sender, EventArgs e) => PerformLayout();
    private int Px(float value) => (int)Math.Round(value * DeviceDpi / 96f);
    private Rectangle StepBounds(int step) => new(Width - Px(step < 0 ? 54 : 28), Px(3), Px(25), Height - Px(6));

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_editor is null || _editor.Parent != _clip || _clip.Parent != this) return;
        var reserve = _number is null ? 0 : Px(54);
        var editorHeight = _editor.PreferredSize.Height;
        _clip.Bounds = new Rectangle(Px(10), Math.Max(Px(3), (Height - editorHeight) / 2), Math.Max(1, Width - Px(20) - reserve), editorHeight);
        // Clip the native spinner; the editor still handles typing, arrows, wheel and validation.
        var spinner = _number?.Controls.Cast<Control>().FirstOrDefault(c => c is not TextBoxBase)?.Width ?? 0;
        _editor.Bounds = new Rectangle(0, 0, _clip.Width + spinner, editorHeight);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hover = true;
        var step = _number is null ? 0 : StepBounds(-1).Contains(e.Location) ? -1 : StepBounds(1).Contains(e.Location) ? 1 : 0;
        if (_hoverStep != step) { _hoverStep = step; Invalidate(); }
        Cursor = step == 0 ? Cursors.IBeam : Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _hoverStep = 0; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        _editor.Focus();
        if (_number is null) return;
        if (StepBounds(-1).Contains(e.Location)) _number.DownButton();
        else if (StepBounds(1).Contains(e.Location)) _number.UpButton();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var p = AppTheme.Current;
        e.Graphics.Clear(Parent?.BackColor ?? p.Card);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        FluentDrawing.InputSurface(e.Graphics, ClientRectangle, DeviceDpi / 96f, ContainsFocus, _hover);
        if (_number is null) return;
        foreach (var step in new[] { -1, 1 })
        {
            var bounds = StepBounds(step);
            var enabled = Enabled && (step < 0 ? _number.Value > _number.Minimum : _number.Value < _number.Maximum);
            if (_hoverStep == step && enabled)
                FluentDrawing.Surface(e.Graphics, bounds, Px(3), p.Hover);
            var ink = p.HighContrast && _hoverStep == step ? p.OnAccent : p.Text;
            using var pen = new Pen(enabled ? ink : p.Disabled, Math.Max(1, DeviceDpi / 96f));
            var x = bounds.Left + bounds.Width / 2; var y = bounds.Top + bounds.Height / 2;
            e.Graphics.DrawLine(pen, x - Px(4), y, x + Px(4), y);
            if (step > 0) e.Graphics.DrawLine(pen, x, y - Px(4), x, y + Px(4));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _editor.Enter -= EditorStateChanged; _editor.Leave -= EditorStateChanged;
            _editor.MouseEnter -= EditorMouseEnter; _editor.MouseLeave -= EditorMouseLeave;
            _editor.FontChanged -= EditorFontChanged;
            if (_number is not null) _number.ValueChanged -= EditorStateChanged;
        }
        base.Dispose(disposing);
    }
}

internal sealed class FluentButton : Button
{
    private bool _hover;
    private bool _pressed;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool AccentAction { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool DropDown { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Selected { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Func<Color>? BackdropColor { get; init; }
    public FluentButton()
    {
        FlatStyle = FlatStyle.Flat; UseVisualStyleBackColor = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (AccentAction && e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
        base.OnMouseDown(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (_pressed) { _pressed = false; Invalidate(); }
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var p = AppTheme.Current; var s = DeviceDpi / 96f; var g = e.Graphics;
        g.Clear(BackdropColor?.Invoke() ?? Parent?.BackColor ?? p.Window);
        g.PixelOffsetMode = PixelOffsetMode.Half;
        var swatch = Tag is "color-swatch";
        var surface = !Enabled || swatch ? BackColor : AccentAction && _hover && !Selected
            ? (_pressed ? FlatAppearance.MouseDownBackColor : FlatAppearance.MouseOverBackColor)
            : FluentDrawing.ButtonSurface(BackColor, Selected, _hover, _hover && MouseButtons == MouseButtons.Left);
        var border = Selected || swatch && _hover ? p.Accent : p.Border;
        var text = DropDown ? FluentChooser.DrawField(g, ClientRectangle, s, surface, border)
            : Rectangle.Inflate(ClientRectangle, -(int)(9 * s), 0);
        if (!DropDown) FluentDrawing.Surface(g, ClientRectangle, 5 * s, surface, border);
        var alignment = TextAlign == ContentAlignment.MiddleLeft ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
        var foreground = swatch ? ForeColor : p.HighContrast && surface == p.Hover ? p.OnAccent : Selected ? p.Accent : ForeColor;
        // Plugins can request a shared vector icon by key and keep Text as a fallback for older hosts.
        if (ImageList is null && ImageKey.Length > 0 && FluentIcons.HasIcon(ImageKey))
        {
            var side = Math.Min(18 * s, Math.Min(Width, Height));
            FluentIcons.Draw(g, ImageKey, new RectangleF((Width - side) / 2, (Height - side) / 2, side, side),
                Enabled ? foreground : p.Disabled);
        }
        else TextRenderer.DrawText(g, Text, Font, text, Enabled ? foreground : p.Disabled,
            alignment | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4), p.Text, surface);
    }
}

internal sealed class FluentToggle : CheckBox
{
    public FluentToggle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        AccessibleRole = AccessibleRole.CheckButton;
    }
    internal static void DrawSwitch(Graphics g, Rectangle bounds, float s, bool active, bool enabled = true)
    {
        var p = AppTheme.Current;
        var track = new RectangleF(bounds.Right - 39 * s, bounds.Top + (bounds.Height - 20 * s) / 2, 36 * s, 20 * s);
        var edge = !enabled ? p.Disabled : active ? p.Accent : p.Muted;
        FluentDrawing.Surface(g, RectangleF.Inflate(track, .5f, .5f), 10 * s,
            active ? edge : p.Field, edge);
        using var knob = new SolidBrush(active ? enabled ? p.OnAccent : p.Card : edge);
        g.FillEllipse(knob, track.X + (active ? 20 : 4) * s, track.Y + 4 * s, 12 * s, 12 * s);
    }

    protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var p = AppTheme.Current; var s = DeviceDpi / 96f; var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? p.Card); g.SmoothingMode = SmoothingMode.AntiAlias;
        DrawSwitch(g, ClientRectangle, s, Checked, Enabled);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Math.Max(0, Width - (int)(51 * s)), Height),
            Enabled ? p.Text : p.Disabled, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -2, -2), p.Text, p.Card);
    }
}

internal class FluentCard : Panel
{
    private readonly float _radius;

    public FluentCard(float radius = 8)
    {
        _radius = radius;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = AppTheme.Current.Card;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var palette = AppTheme.Current;
        e.Graphics.Clear(Parent?.BackColor ?? palette.Window);
        FluentDrawing.Surface(e.Graphics, ClientRectangle, _radius * DeviceDpi / 96f, palette.Card, palette.Border);
    }
}

internal sealed class FluentSettingRow() : FluentCard(7) { }

/// <summary>Native, keyboard-accessible buttons using the capture toolbar's shared surface and icons.</summary>
internal sealed class FluentToolbar : FlowLayoutPanel
{
    public FluentToolbar()
    {
        DoubleBuffered = true; ResizeRedraw = true; AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink; WrapContents = true;
    }
}

internal sealed class FluentToolbarButton : Button
{
    private UiTransition? _clickMotion;
    private System.Windows.Forms.Timer? _feedbackTimer;
    private float _pulse;
    private string? _feedback;
    private bool _failed;
    private bool _hover;
    private bool _pressed;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string IconId { get; set; } = "";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Selected
    {
        get;
        set { field = value; Invalidate(); }
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Func<Color>? BackdropColor { get; init; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Color Accent { get; init; } = AnnotationBar.DefaultAccent;
    public FluentToolbarButton()
    {
        AutoSize = false; FlatStyle = FlatStyle.Flat; UseVisualStyleBackColor = false;
        TextAlign = ContentAlignment.MiddleCenter;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
    protected override void OnClick(EventArgs e)
    {
        (_clickMotion ??= new UiTransition()).Start(240, progress =>
        {
            _pulse = 1 - progress;
            Invalidate();
        });
        base.OnClick(e);
    }

    internal void ShowFeedback(string message, bool failed = false)
    {
        if (_feedbackTimer is null)
        {
            _feedbackTimer = new System.Windows.Forms.Timer { Interval = 1250 };
            _feedbackTimer.Tick += (_, _) => ClearFeedback();
        }
        _feedbackTimer.Stop();
        _feedback = message;
        _failed = failed;
        _feedbackTimer.Start();
        Invalidate();
    }

    private void ClearFeedback()
    {
        _feedbackTimer?.Stop();
        _feedback = null;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _clickMotion?.Dispose();
            _feedbackTimer?.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); ClearFeedback(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && _pressed) { _pressed = false; Invalidate(); }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var p = AppTheme.Current; var scale = DeviceDpi / 96f; var g = e.Graphics;
        g.Clear(BackdropColor?.Invoke() ?? Parent?.BackColor ?? p.Window);
        var highlighted = Enabled && (Selected || _hover);
        FluentDrawing.ToolbarButton(g, ClientRectangle, scale, Enabled && Selected, Enabled && _hover,
            Enabled && _hover && _pressed, Focused && ShowFocusCues);
        var color = !Enabled ? p.Disabled : p.HighContrast && highlighted ? p.OnAccent
            : Selected ? AppTheme.SelectedIcon(Accent) : p.Text;
        var content = ClientRectangle;
        if (_feedback is not null && Enabled)
        {
            color = _failed ? p.ErrorText : p.SuccessText;
            var fill = p.HighContrast ? p.Card : Color.FromArgb(p.Dark ? 44 : 22, color);
            FluentDrawing.Surface(g, RectangleF.Inflate(content, -2 * scale, -2 * scale), 5 * scale, fill,
                p.HighContrast ? color : null);
        }
        if (_pulse > 0 && !p.HighContrast)
            FluentDrawing.Surface(g, RectangleF.Inflate(content, -2 * scale, -2 * scale), 5 * scale,
                Color.FromArgb((int)(62 * _pulse), p.Accent));
        if (_pressed || _pulse > 0)
            content.Offset(0, (int)Math.Round(scale * (_pressed ? 1 : _pulse)));
        var icon = IconId;
        if (_feedback is not null && (icon.Length > 0 || TextRenderer.MeasureText(_feedback, Font).Width > Width - 6 * scale))
            icon = _failed ? "close" : "check";
        if (icon.Length > 0)
            FluentDrawing.ToolbarGlyph(g, icon, content, scale, color);
        else TextRenderer.DrawText(g, _feedback ?? Text, Font, content, color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

internal sealed class FluentToolbarDivider : Control
{
    public FluentToolbarDivider() { DoubleBuffered = true; TabStop = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? AppTheme.Current.Window);
        var scale = DeviceDpi / 96f;
        using var pen = new Pen(AppTheme.Current.Border);
        e.Graphics.DrawLine(pen, Width / 2f, 5 * scale, Width / 2f, Height - 5 * scale);
    }
}
