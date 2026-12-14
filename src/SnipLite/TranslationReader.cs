namespace SnipLite;

internal enum TranslationCopy { Source, Result, Bilingual }
internal sealed record TranslationPair(string Source, string Result, RectangleF Bounds);

// A single scroll surface keeps corresponding paragraphs together even when wrapping differs.
internal sealed class TranslationReader : Panel
{
    private sealed class TextCell(TranslationReader owner) : RichTextBox
    {
        protected override void OnMouseWheel(MouseEventArgs e) => owner.ScrollReader(e);
    }

    private readonly List<(RichTextBox? Source, RichTextBox Result)> _rows = [];
    private readonly Action<RectangleF> _highlight;
    private readonly Action<int> _zoom;
    private readonly Font _baseFont;
    private Font _readingFont;
    private bool _arranging;
    private int _layoutWidth;
    private int Px(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    internal TranslationReader(Font font, Action<RectangleF> highlight, Action<int> zoom)
    {
        _baseFont = font;
        _highlight = highlight;
        _zoom = zoom;
        _readingFont = ReadingFont(100);
        DoubleBuffered = true;
        AutoScroll = true;
        BackColor = AppTheme.Current.Card;
    }

    private Font ReadingFont(int percent) => new(_baseFont.FontFamily,
        Math.Max(11, _baseFont.SizeInPoints + 1) * percent / 100f, GraphicsUnit.Point);

    internal void Zoom(int percent)
    {
        var previous = _readingFont;
        _readingFont = ReadingFont(percent);
        foreach (Control cell in Controls) cell.Font = _readingFont;
        previous.Dispose();
        ArrangeRows();
    }

    internal RichTextBox? ActiveCell => Controls.OfType<RichTextBox>().FirstOrDefault(c => c.Focused);

    private void ScrollReader(MouseEventArgs e)
    {
        if (ModifierKeys.HasFlag(Keys.Control)) _zoom(Math.Sign(e.Delta));
        else base.OnMouseWheel(e);
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }

    protected override void OnMouseWheel(MouseEventArgs e) => ScrollReader(e);

    internal void Populate(IReadOnlyList<TranslationPair> pairs, bool paired)
    {
        _highlight(RectangleF.Empty);
        SuspendLayout();
        _rows.Clear();
        while (Controls.Count > 0) Controls[0].Dispose();
        AutoScrollPosition = Point.Empty;

        RichTextBox Cell(string text, bool source, RectangleF bounds)
        {
            var cell = new TextCell(this)
            {
                Text = text, ReadOnly = true, DetectUrls = false, WordWrap = true,
                ScrollBars = RichTextBoxScrollBars.None, BorderStyle = BorderStyle.None,
                Font = _readingFont, AccessibleName = source ? UiText.T("原文") : UiText.T("译文")
            };
            if (!bounds.IsEmpty)
            {
                cell.MouseEnter += (_, _) => _highlight(bounds);
                cell.MouseLeave += (_, _) => _highlight(RectangleF.Empty);
            }
            Controls.Add(cell);
            return cell;
        }

        if (paired)
        {
            foreach (var pair in pairs)
                _rows.Add((Cell(pair.Source, true, pair.Bounds), Cell(pair.Result, false, pair.Bounds)));
        }
        else if (pairs.Count > 0)
            _rows.Add((null, Cell(string.Join(Environment.NewLine + Environment.NewLine,
                pairs.Select(p => p.Result)), false, RectangleF.Empty)));
        ApplyColors();
        ResumeLayout(false);
        ArrangeRows();
    }

    internal void ApplyColors()
    {
        var palette = AppTheme.Current;
        BackColor = palette.Card;
        foreach (var row in _rows)
        {
            if (row.Source is { } source)
            {
                source.ForeColor = palette.Muted;
                source.BackColor = palette.Card;
            }
            row.Result.ForeColor = palette.Text;
            row.Result.BackColor = palette.Card;
        }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // Changing height only changes the scroll range, not the line wrapping.
        if (_layoutWidth != Width) ArrangeRows();
    }

    private void ArrangeRows()
    {
        if (_arranging || Width < 1 || _rows is null) return;
        _arranging = true;
        _layoutWidth = Width;
        SuspendLayout();
        try
        {
            var pad = Px(10);
            // Reserve both insets and the vertical scrollbar before laying out either column.
            var viewport = Math.Min(ClientSize.Width, Width - SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi));
            var width = Math.Max(1, viewport - 2 * pad);
            var top = pad;
            var scroll = AutoScrollPosition.Y;
            int Fit(RichTextBox cell, int x, int y, int w)
            {
                var height = TextRenderer.MeasureText(cell.Text, cell.Font, new Size(Math.Max(1, w - Px(6)), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height;
                cell.SetBounds(x, y + scroll, w, Math.Max(height, cell.Font.Height) + Px(5));
                if (cell.IsHandleCreated && cell.TextLength > 0)
                {
                    var last = cell.GetPositionFromCharIndex(cell.TextLength - 1);
                    if (last.Y >= 0) cell.Height = Math.Max(cell.Height, last.Y + cell.Font.Height + Px(4));
                }
                return cell.Height;
            }
            foreach (var (source, result) in _rows)
            {
                if (source is not null && width >= Px(480))
                {
                    int half = (width - pad) / 2;
                    top += Math.Max(Fit(source, pad, top, half), Fit(result, pad * 2 + half, top, half));
                }
                else
                {
                    if (source is not null) top += Fit(source, pad, top, width) + Px(3);
                    top += Fit(result, pad, top, width);
                }
                top += 2 * pad;
            }
            AutoScrollMinSize = new Size(1, Math.Max(0, top - pad));
        }
        finally { ResumeLayout(true); _arranging = false; }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var line = new Pen(AppTheme.Current.Border);
        for (var i = 1; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var y = (row.Source ?? row.Result).Top - Px(10);
            e.Graphics.DrawLine(line, Px(10), y, ClientSize.Width - Px(10), y);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _readingFont.Dispose();
        base.Dispose(disposing);
    }
}
