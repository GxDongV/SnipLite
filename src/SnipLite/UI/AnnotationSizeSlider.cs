using System.Drawing.Drawing2D;

namespace SnipLite;

internal sealed class AnnotationSizeSlider : Control
{
    private readonly float _scale;
    private readonly int _minimum;
    private const int Maximum = AnnotationBar.MaxStrokeWidth;
    private readonly UiTransition _motion = new();
    private readonly UiTransition _feedback = new();
    private int _value;
    private float _position;
    private float _radius = 6;
    private bool _hover;
    private bool _dragging;
    private int _offset;

    internal event Action? DragStarted;
    internal event Action<int>? Changed;
    internal event Action? Dismissed;

    internal AnnotationSizeSlider(AnnotationBar bar, string id)
    {
        _scale = bar.Scale;
        _minimum = bar.MinimumWidth;
        _value = Math.Clamp((int)Math.Round(bar.ActiveWidth), _minimum, Maximum);
        _position = Fraction;
        Size = new Size(Px(282), Px(74));
        DoubleBuffered = ResizeRedraw = true;
        BackColor = SnipMenuRenderer.Back;
        AccessibleName = AnnotationBar.Hint(id, false);
        AccessibleRole = AccessibleRole.Slider;
    }

    private int Px(float units) => (int)Math.Round(units * _scale);
    private float Fraction => (_value - _minimum) / (float)(Maximum - _minimum);
    private int StartX => Px(18);
    private int Span => Math.Max(1, Width - Px(88));
    private int ThumbX => StartX + (int)Math.Round(_position * Span);
    private int TrackY => Px(51);
    private bool Hit(Point p) => p.X >= StartX - Px(12) && p.X <= StartX + Span + Px(12)
        && p.Y >= Px(4) && p.Y <= Height - Px(4);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var theme = AppTheme.Current;
        var accent = _dragging ? theme.AccentPressed : _hover ? theme.AccentHover : theme.Accent;
        var right = StartX + Span;
        var x = ThumbX;
        var y = TrackY;
        var mid = Px(21);
        var tip = Px(1);
        var end = Px(9);
        using var taper = new GraphicsPath();
        taper.AddArc(StartX - tip, mid - tip, tip * 2, tip * 2, 90, 180);
        taper.AddArc(right - end, mid - end, end * 2, end * 2, 270, 180);
        taper.CloseFigure();
        using var remaining = new SolidBrush(theme.HighContrast ? theme.Muted : Color.FromArgb(72, theme.Accent));
        using var active = new SolidBrush(accent);
        g.FillPath(remaining, taper);
        var state = g.Save();
        if (_position < 1) g.SetClip(new Rectangle(0, 0, x, Height), CombineMode.Intersect);
        g.FillPath(active, taper);
        g.Restore(state);

        using var rail = new Pen(theme.HighContrast ? theme.Text : Color.FromArgb(130, theme.Muted), Px(4))
            { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(rail, StartX, y, right, y);
        rail.Color = accent;
        g.DrawLine(rail, StartX, y, x, y);
        var outer = Px(10);
        var inner = _radius * _scale;
        using var knob = new SolidBrush(theme.Card);
        using var edge = new Pen(Focused && ShowFocusCues ? theme.Accent : theme.Border, _scale);
        g.FillEllipse(knob, x - outer, y - outer, outer * 2, outer * 2);
        g.DrawEllipse(edge, x - outer, y - outer, outer * 2, outer * 2);
        g.FillEllipse(active, x - inner, y - inner, inner * 2, inner * 2);
        using var label = new Font("Segoe UI", 13 * _scale, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, $"{_value} px", label, new Rectangle(right + Px(12), 0, Px(54), Height),
            theme.Text, TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private void Apply(int value, bool animate)
    {
        value = Math.Clamp(value, _minimum, Maximum);
        if (value == _value) return;
        _value = value;
        var from = _position;
        var to = Fraction;
        // Only ease jumps. Captured pointer movement should never queue behind an animation.
        if (animate)
            _motion.Start(125, t =>
            {
                _position = from + (to - from) * t;
                Invalidate();
            });
        else
        {
            _motion.Stop();
            _position = to;
            Invalidate();
        }
        Changed?.Invoke(value);
        AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
    }

    private void Slide(int x, bool animate) =>
        Apply(_minimum + (int)Math.Round((x - _offset - StartX) * (Maximum - _minimum) / (double)Span), animate);

    private void Feedback()
    {
        var from = _radius;
        var to = _dragging ? 5 : _hover ? 7.5f : 6;
        _feedback.Start(100, t =>
        {
            _radius = from + (to - from) * t;
            Invalidate();
        });
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Hit(e.Location)) return;
        Focus();
        _dragging = Capture = true;
        DragStarted?.Invoke();
        var onThumb = Math.Abs(e.Y - TrackY) <= Px(10) && Math.Abs(e.X - ThumbX) <= Px(10);
        _offset = onThumb && e.X > StartX && e.X < StartX + Span ? e.X - ThumbX : 0;
        Feedback();
        Slide(e.X, true);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hover = Hit(e.Location);
        if (hover != _hover)
        {
            _hover = hover;
            Cursor = hover ? Cursors.Hand : Cursors.Default;
            if (!_dragging) Feedback();
        }
        if (_dragging) Slide(e.X, false);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        if (!_dragging) Feedback();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragging && e.Button == MouseButtons.Left)
        {
            Slide(e.X, false);
            Capture = false;
        }
        base.OnMouseUp(e);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (_dragging && !Capture)
        {
            _dragging = false;
            if (!Disposing && !IsDisposed) Feedback();
        }
        base.OnMouseCaptureChanged(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Left: case Keys.Down: Apply(_value - 1, true); break;
            case Keys.Right: case Keys.Up: Apply(_value + 1, true); break;
            case Keys.Home: Apply(_minimum, true); break;
            case Keys.End: Apply(Maximum, true); break;
            case Keys.Enter: case Keys.Escape: case Keys.Space: Dismissed?.Invoke(); break;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
        return true;
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new SliderAccessibility(this);

    private sealed class SliderAccessibility(AnnotationSizeSlider slider) : ControlAccessibleObject(slider)
    {
        public override string? Value
        {
            get => $"{slider._value}";
            set { if (int.TryParse(value, out var size)) slider.Apply(size, true); }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _motion.Dispose();
            _feedback.Dispose();
        }
        base.Dispose(disposing);
    }
}
