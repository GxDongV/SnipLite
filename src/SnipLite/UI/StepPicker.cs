using System.Drawing.Drawing2D;

namespace SnipLite;

internal sealed class StepPicker : Control
{
    private readonly AnnotationBar _bar;
    private readonly Action _changed;
    private int _hover = -1;
    private int _focus;
    private const int Count = 6;
    private int Selected => (int)_bar.StepStyle + (_bar.Fill ? 0 : 3);
    private int Px(int units) => (int)Math.Round(units * _bar.Scale);
    internal event Action? Confirmed;

    internal StepPicker(AnnotationBar bar, Action changed)
    {
        _bar = bar;
        _changed = changed;
        _focus = Math.Max(0, Selected);
        Size = new Size(Px(166), Px(112));
        DoubleBuffered = true;
        ResizeRedraw = true;
        Cursor = Cursors.Hand;
        AccessibleName = AnnotationBar.Hint("stepstyle", false);
        AccessibleRole = AccessibleRole.List;
        BackColor = SnipMenuRenderer.Back;
    }

    private Rectangle Cell(int index)
    {
        const int columns = 3;
        var pitch = (Width - Px(10)) / columns;
        return new Rectangle(Px(6) + index % columns * pitch, Px(6) + index / columns * Px(51),
            pitch - Px(3), Px(48));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var theme = AppTheme.Current;
        g.Clear(theme.Card);
        for (var i = 0; i < Count; ++i)
        {
            var cell = Cell(i);
            var selected = i == Selected;
            var focused = Focused && ShowFocusCues && i == _focus;
            var highlighted = selected || i == _hover || focused;
            var surface = selected ? theme.AccentSoft : highlighted ? theme.Hover : theme.Card;
            if (highlighted)
                FluentDrawing.Surface(g, cell, Px(6), surface, selected || focused ? theme.Accent : null);
            var sample = new StepShape
            {
                Center = new Point(cell.Left + cell.Width / 2, cell.Top + cell.Height / 2),
                Number = 1, Sequence = _bar.StepSequence, Color = _bar.StepPreviewColor(surface),
                Width = Px(28),
                Style = (StepStyle)(i % 3),
                Fill = i < 3
            };
            sample.Draw(g);
        }
    }

    private void SelectCell(int index)
    {
        if (Selected != index)
        {
            _bar.StepStyle = (StepStyle)(index % 3);
            _bar.Fill = index < 3;
            _changed();
        }
        Confirmed?.Invoke();
    }

    private int Hit(Point p)
    {
        for (var i = 0; i < Count; i++) if (Cell(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        _pressed = Hit(e.Location);
    }

    private int _pressed = -1;
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        var pressed = _pressed;
        _pressed = -1;
        if (pressed >= 0 && pressed == Hit(e.Location)) SelectCell(pressed);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hover = Hit(e.Location);
        if (hover != _hover) { _hover = hover; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; Invalidate(); }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Space or Keys.Enter)
        {
            SelectCell(_focus);
            return true;
        }
        if (keyData is not (Keys.Left or Keys.Right or Keys.Up or Keys.Down)) return base.ProcessCmdKey(ref msg, keyData);
        _focus = (_focus + (keyData switch { Keys.Left => -1, Keys.Right => 1, _ => 3 }) + Count) % Count;
        Invalidate();
        return true;
    }
}
