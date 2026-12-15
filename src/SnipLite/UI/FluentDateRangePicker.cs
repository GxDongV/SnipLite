using System.Drawing.Drawing2D;
using System.Globalization;
using SnipLite.Localization;

namespace SnipLite;

/// <summary>Inclusive local dates. Only the second click commits a range.</summary>
internal sealed class FluentDateRangePicker : Button
{
    private bool _hover, _open, _clearing;
    internal DateTime? Start { get; private set; }
    internal DateTime? End { get; private set; }
    internal event Action? RangeChanged;
    private float ScaleFactor => DeviceDpi / 96f;

    internal FluentDateRangePicker()
    {
        FlatStyle = FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.DropList;
        SetRange(null, null);
    }

    internal void SetRange(DateTime? start, DateTime? end)
    {
        Start = start?.Date;
        End = end?.Date;
        if (Start > End) (Start, End) = (End, Start);
        AccessibleName = $"{Start?.ToString("yyyy-MM-dd") ?? UiText.T("开始日期")} → {End?.ToString("yyyy-MM-dd") ?? UiText.T("结束日期")}";
        Invalidate();
    }

    internal void ClearRange()
    {
        SetRange(null, null);
        RangeChanged?.Invoke();
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        _clearing = e.Button == MouseButtons.Left && e.X > Width - 30 * ScaleFactor;
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _clearing = false;
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (_open || IsDisposed) return;
        if (Start != null && _clearing)
        {
            ClearRange();
            return;
        }
        var screen = Screen.FromControl(this).WorkingArea;
        var field = RectangleToScreen(ClientRectangle);
        var space = new Size(screen.Width, Math.Max(field.Top - screen.Top, screen.Bottom - field.Bottom));
        var calendar = new RangeCalendar(Start, End, Font, ScaleFactor, space);
        FluentChooser.ShowControl(this, ClientRectangle, calendar, menu =>
        {
            menu.Opened += (_, _) => { _open = true; Invalidate(); calendar.Focus(); };
            menu.Closed += (_, _) => { _open = false; Invalidate(); };
            calendar.Accept += (first, last) =>
            {
                SetRange(first, last);
                menu.Close(ToolStripDropDownCloseReason.ItemClicked);
                RangeChanged?.Invoke();
            };
            calendar.Cancel += () => menu.Close(ToolStripDropDownCloseReason.Keyboard);
        });
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = AppTheme.Current;
        var g = e.Graphics;
        var s = ScaleFactor;
        g.Clear(Parent?.BackColor ?? p.Card);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        var active = _open || Focused && ShowFocusCues;
        FluentDrawing.Surface(g, ClientRectangle, 5 * s, p.Field, active ? p.Accent : _hover ? p.Muted : p.Border);
        const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        var half = (Width - (int)(30 * s)) / 2;
        var mid = Height / 2f;
        void DrawDate(int x, DateTime? date, string placeholder) =>
            TextRenderer.DrawText(g, date?.ToString("yyyy-MM-dd") ?? UiText.T(placeholder), Font,
                new Rectangle(x + (int)(10 * s), 0, half - (int)(20 * s), Height),
                date.HasValue ? p.Text : p.Muted, flags);
        DrawDate(0, Start, "开始日期");
        DrawDate(half, End, "结束日期");
        using var pen = new Pen(active ? p.Accent : p.Muted, 1.25f * s)
            { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLine(pen, half - 6 * s, mid, half + 6 * s, mid);
        g.DrawLine(pen, half + 3 * s, mid - 3 * s, half + 6 * s, mid);
        g.DrawLine(pen, half + 3 * s, mid + 3 * s, half + 6 * s, mid);
        var cx = Width - 16 * s;
        if (_hover && Start.HasValue)
        {
            FluentIcons.Draw(g, "close", new RectangleF(cx - 8 * s, mid - 8 * s, 16 * s, 16 * s), p.Muted);
            return;
        }
        using var path = FluentDrawing.Rounded(new RectangleF(cx - 7 * s, mid - 6 * s, 14 * s, 13 * s), 2 * s);
        g.DrawPath(pen, path);
        g.DrawLine(pen, cx - 7 * s, mid - 2 * s, cx + 7 * s, mid - 2 * s);
        foreach (int i in new[] { -3, 3 }) g.DrawLine(pen, cx + i * s, mid - 8 * s, cx + i * s, mid - 4 * s);
    }
}

internal sealed class RangeCalendar : Control
{
    private readonly CultureInfo _culture = CultureInfo.GetCultureInfo(LanguageService.CurrentLanguage);
    private readonly int _months, _cell, _pad, _head, _row;
    private readonly float _scale;
    private readonly DateTime? _start, _end;
    private DateTime _month, _cursor;
    private DateTime? _anchor, _hover;
    private int _nav;
    private bool _keyboard;
    internal event Action<DateTime, DateTime>? Accept;
    internal event Action? Cancel;
    private int PanelWidth => _cell * 7 + 2 * _pad;
    private int Px(int n) => (int)Math.Round(n * _scale);
    private static DateTime First(DateTime day) => new(day.Year, day.Month, 1);

    internal RangeCalendar(DateTime? start, DateTime? end, Font font, float scale, Size space)
    {
        _scale = scale;
        Font = font;
        _start = start;
        _end = end;
        _cursor = start ?? DateTime.Today;
        _month = First(_cursor);
        _pad = Px(10);
        _head = Px(42);
        _months = space.Width >= Px(520) ? 2 : 1;
        _cell = Math.Min(Px(36), (space.Width / _months - 3 * _pad) / 7);
        _row = Math.Clamp((space.Height - _head - 3 * _pad) / 7, Px(20), Px(32));
        Size = new Size(PanelWidth * _months, _head + _row * 7 + _pad);
        DoubleBuffered = true;
        TabStop = true;
        SetStyle(ControlStyles.Selectable, true);
        AccessibleName = UiText.T("开始日期");
    }

    private Rectangle Cell(int panel, int index) =>
        new(panel * PanelWidth + _pad + index % 7 * _cell, _head + (1 + index / 7) * _row, _cell, _row);
    private DateTime GridStart(int panel)
    {
        var first = _month.AddMonths(panel);
        return first.AddDays(-((int)first.DayOfWeek + 6) % 7);
    }

    internal Rectangle DayBounds(DateTime date)
    {
        for (var panel = 0; panel < _months; panel++)
            if (First(date) == _month.AddMonths(panel))
                return Cell(panel, (date.Date - GridStart(panel)).Days);
        return Rectangle.Empty;
    }

    private DateTime? HitDay(Point pt)
    {
        if (!ClientRectangle.Contains(pt)) return null;
        var x = pt.X % PanelWidth - _pad;
        var y = pt.Y - _head - _row;
        if (x < 0 || x >= 7 * _cell || y < 0 || y >= 6 * _row) return null;
        return GridStart(pt.X / PanelWidth).AddDays(y / _row * 7 + x / _cell);
    }

    private Rectangle NavBox(int step)
    {
        var width = Px(26);
        var x = _pad + (Math.Abs(step) == 12 ? 0 : width);
        return new Rectangle(step < 0 ? x : Width - x - width, (_head - width) / 2, width, width);
    }

    private static readonly int[] Steps = [-12, -1, 1, 12];
    private int HitNav(Point pt) => Array.Find(Steps, n => NavBox(n).Contains(pt));
    private void Shift(int amount)
    {
        if (_month.Year <= 2 && amount < 0 || _month.Year >= 9997 && amount > 0) return;
        _month = _month.AddMonths(amount);
        _cursor = _month;
        _hover = null;
        Invalidate();
    }

    private void Pick(DateTime day)
    {
        _cursor = day;
        if (_anchor is { } first)
        {
            if (first > day) (first, day) = (day, first);
            Accept?.Invoke(first, day);
            return;
        }
        _anchor = _hover = day;
        AccessibleName = UiText.T("结束日期");
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var day = HitDay(e.Location);
        var nav = HitNav(e.Location);
        if (_hover == day && _nav == nav && !_keyboard) return;
        _keyboard = false;
        _hover = day;
        _nav = nav;
        Cursor = day.HasValue || nav != 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = null;
        _nav = 0;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        var nav = HitNav(e.Location);
        if (nav != 0) Shift(nav);
        else if (HitDay(e.Location) is { } day) Pick(day);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (e.Delta != 0) Shift(-Math.Sign(e.Delta));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Cancel?.Invoke(); return true; }
        if (keyData is Keys.Enter or Keys.Space) { Pick(_cursor); return true; }
        var diff = keyData switch { Keys.Left => -1, Keys.Right => 1, Keys.Up => -7, Keys.Down => 7, _ => 0 };
        if (keyData is Keys.PageUp or Keys.PageDown) Shift(keyData == Keys.PageUp ? -1 : 1);
        else if (diff != 0)
        {
            _cursor = _cursor.AddDays(diff);
            if (DayBounds(_cursor).IsEmpty) _month = First(_cursor);
        }
        else return base.ProcessCmdKey(ref msg, keyData);
        _keyboard = true;
        _hover = _cursor;
        Invalidate();
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = AppTheme.Current;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.Clear(p.Card);
        const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        using var bold = new Font(Font, FontStyle.Bold);
        using var weekFont = new Font(Font.FontFamily, Math.Max(7, Font.SizeInPoints - 1f));
        using var edge = new Pen(p.Border);
        g.DrawLine(edge, 0, _head, Width, _head);
        if (_months == 2) g.DrawLine(edge, PanelWidth, _head + _pad, PanelWidth, Height - _pad);
        var start = _anchor ?? _start;
        var end = _anchor.HasValue ? _hover ?? _anchor : _end;
        if (start > end) (start, end) = (end, start);
        var today = DateTime.Today;
        using var band = new SolidBrush(p.AccentSoft);
        foreach (var step in Steps)
        {
            var r = NavBox(step);
            if (_nav == step) FluentDrawing.Surface(g, r, Px(5), p.Hover);
            var dir = Math.Sign(step);
            var twice = Math.Abs(step) == 12;
            var cy = r.Top + r.Height / 2f;
            using var pen = new Pen(_nav == step ? p.Accent : p.Muted, 1.4f * _scale)
                { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            for (int j = 0; j < (twice ? 2 : 1); j++)
            {
                var x = r.Left + r.Width / 2f + (twice ? (j - .5f) * Px(5) : 0);
                var d = dir * Px(2);
                g.DrawLines(pen, new PointF[] { new(x - d, cy - Px(4)), new(x + d, cy), new(x - d, cy + Px(4)) });
            }
        }
        for (var panel = 0; panel < _months; panel++)
        {
            var month = _month.AddMonths(panel);
            var header = new Rectangle(panel * PanelWidth, 0, PanelWidth, _head);
            TextRenderer.DrawText(g, month.ToString("Y", _culture), bold, header, p.Text, flags);
            for (int col = 0; col < 7; col++)
            {
                var r = Cell(panel, col);
                r.Y -= _row;
                var weekday = (DayOfWeek)((col + 1) % 7);
                var label = _culture.DateTimeFormat.GetAbbreviatedDayName(weekday);
                if (TextRenderer.MeasureText(g, label, weekFont, Size.Empty, flags).Width > r.Width - 2)
                    label = _culture.DateTimeFormat.GetShortestDayName(weekday);
                TextRenderer.DrawText(g, label, weekFont, r, p.Muted, flags);
            }
            var grid = GridStart(panel);
            for (int i = 0; i < 42; i++)
            {
                var day = grid.AddDays(i);
                var inMonth = day.Month == month.Month;
                var r = Cell(panel, i);
                var selected = inMonth && (day == start || day == end);
                var between = inMonth && day >= start && day <= end;
                var hovered = day == _hover && (inMonth || DayBounds(day).IsEmpty);
                var side = Math.Min(_row, _cell) - Px(4);
                var tile = new Rectangle(r.X + (r.Width - side) / 2, r.Y + (r.Height - side) / 2, side, side);
                if (between && start != end)
                {
                    var left = day == start ? r.Left + r.Width / 2 : r.Left;
                    var right = day == end ? r.Left + r.Width / 2 : r.Right;
                    g.FillRectangle(band, left, tile.Top, right - left, side);
                }
                var current = inMonth && day == today;
                if (current || selected || hovered)
                    FluentDrawing.Surface(g, tile, Px(5), selected ? p.Accent : hovered ? p.AccentSoft : null,
                        current && !selected ? p.Accent : null);
                var color = selected || p.HighContrast && (between || hovered) ? p.OnAccent :
                    current || hovered ? p.Accent : !inMonth ? p.Disabled : p.Text;
                TextRenderer.DrawText(g, day.Day.ToString(_culture), Font, r, color, flags);
            }
        }
    }
}
