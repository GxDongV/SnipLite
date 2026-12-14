using System.Globalization;

namespace SnipLite;

/// <summary>The toolbar draws the field. Only its digits become a native edit control during input.</summary>
internal sealed class StepNumberEditor : TextBox
{
    private readonly AnnotationBar _bar;
    private readonly Func<StepShape?> _selection;
    private readonly Action _record, _refresh;
    private Font? _digits;
    private int _remainder;
    private long _wheelTime;

    internal StepNumberEditor(Control owner, AnnotationBar bar, Func<StepShape?> selection, Action record, Action refresh)
    {
        _bar = bar;
        _selection = selection;
        _record = record;
        _refresh = refresh;
        Visible = false;
        TabStop = false;
        BorderStyle = BorderStyle.None;
        ImeMode = ImeMode.Disable;
        MaxLength = 3;
        bar.NumberEditor = this;
        owner.Controls.Add(this);
    }

    internal int Value => _selection()?.Number ?? _bar.Steps.Next;
    private Rectangle Field => _bar.ItemBounds("stepstart");
    internal bool Editing { get; private set; }
    private int Draft => int.TryParse(Text, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
        ? Math.Clamp(n, StepNumbering.Min, StepNumbering.Max) : Value;

    internal static Rectangle Digits(Rectangle field, float scale) =>
        Rectangle.FromLTRB(field.Left + (int)Math.Round(28 * scale), field.Top,
            field.Right - (int)Math.Round(3 * scale), field.Bottom);

    internal void Begin()
    {
        if (Field.IsEmpty || Editing) return;
        AccessibleName = AnnotationBar.Hint("stepstart", false);
        Text = Value.ToString(CultureInfo.InvariantCulture);
        Editing = true;
        AlignToField();
        Show();
        BringToFront();
        Focus();
        SelectAll();
        Parent?.Invalidate(Field);
    }

    internal void AlignToField()
    {
        if (!Editing) return;
        if (Field.IsEmpty) { Finish(cancel: true); return; }
        var size = 14 * _bar.Scale;
        if (_digits?.Size != size)
        {
            var old = _digits;
            Font = _digits = new Font("Segoe UI", size, GraphicsUnit.Pixel);
            old?.Dispose();
        }
        BackColor = AppTheme.Current.Field;
        ForeColor = AppTheme.Current.Text;
        var rect = Digits(Field, _bar.Scale);
        SetBounds(rect.Left, rect.Top + (rect.Height - Height) / 2, Math.Max(1, rect.Width), Height);
    }

    internal void Finish(bool cancel = false)
    {
        if (!Editing) return;
        Editing = false;
        var value = Draft;
        Hide();
        if (!cancel) Apply(value);
        Parent?.Invalidate(Field);
    }

    private void Apply(int value)
    {
        if (value == Value) return;
        if (_selection() is { Numbered: true } step)
        {
            _record();
            step.Number = value;
            _refresh();
        }
        else _bar.Steps.Next = value;
        Parent?.Invalidate(Field);
    }

    private void Adjust(int delta)
    {
        var value = Math.Clamp((Editing ? Draft : Value) + delta, StepNumbering.Min, StepNumbering.Max);
        if (!Editing) { Apply(value); return; }
        Text = value.ToString(CultureInfo.InvariantCulture);
        SelectAll();
    }

    internal bool Wheel(Point location, int delta)
    {
        if (_bar.Tool != ToolKind.Step || _bar.StepSequence == StepSequence.None || !Field.Contains(location)) return false;
        var now = Environment.TickCount64;
        if (now - _wheelTime > 750 || Math.Sign(delta) != Math.Sign(_remainder)) _remainder = 0;
        _wheelTime = now;
        _remainder += delta;
        const int detent = 120;
        if (Math.Abs(_remainder) >= detent) Adjust(_remainder / detent);
        _remainder %= detent;
        return true;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!Wheel(e.Location + new Size(Location), e.Delta)) { base.OnMouseWheel(e); return; }
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Finish(cancel: Disposing || Parent?.Disposing == true);
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        if (!char.IsAsciiDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true;
        base.OnKeyPress(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keys)
    {
        if (keys is Keys.Up or Keys.Down) { Adjust(keys == Keys.Up ? 1 : -1); return true; }
        if (keys is Keys.Enter or Keys.Escape or Keys.Tab)
        {
            Finish(cancel: keys == Keys.Escape);
            Parent?.Focus();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keys);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _digits?.Dispose();
        base.Dispose(disposing);
    }
}
