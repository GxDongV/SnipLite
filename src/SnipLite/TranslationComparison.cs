namespace SnipLite;

internal sealed class TranslationComparison : FluentCard
{
    private readonly TranslationReader _reader;
    private readonly FluentToolbarButton _paired, _whole, _minus, _percent, _plus, _collapse;
    private readonly FluentToolbarButton _source, _result, _both;
    private readonly Label _message;
    private readonly ToolTip _tips = new();
    private IReadOnlyList<TranslationPair> _pairs = [];
    private Rectangle _available, _lastAnchor, _toolbar;
    internal readonly record struct ToolbarRows(Rectangle Main, Rectangle Options, Rectangle Message);
    private ToolbarRows _rows;
    private bool _overlapsRows;
    private Rectangle? _manual;
    private int _zoom = 100;
    private Point? _pointer;
    private Rectangle _initial;
    private AnchorStyles _edges;
    private int Px(int units) => (int)Math.Round(units * DeviceDpi / 96f);

    internal TranslationComparison(Font font, Action collapse, Action<TranslationCopy, FluentToolbarButton> copy, Action<RectangleF> highlight)
    {
        Font = font;
        _reader = new TranslationReader(font, highlight, AdjustZoom);
        _message = new Label { TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true };
        Controls.AddRange([_reader, _message]);
        _paired = Button("逐段", () => { if (!_paired!.Selected) Read(true); });
        _whole = Button("整篇", () => { if (!_whole!.Selected) Read(false); });
        _whole.Selected = true;
        _minus = Button("−", () => AdjustZoom(-1));
        _percent = Button("100%", () => AdjustZoom(0));
        _plus = Button("+", () => AdjustZoom(1));
        _collapse = Button("收起对照", collapse, "minimize");
        FluentToolbarButton CopyButton(string label, TranslationCopy kind)
        {
            var button = Button(label);
            button.Click += (_, _) => copy(kind, button);
            return button;
        }
        _source = CopyButton("复制原文", TranslationCopy.Source);
        _both = CopyButton("复制双语", TranslationCopy.Bilingual);
        _result = CopyButton("复制译文", TranslationCopy.Result);
        RefreshLabels();
        ApplyColors();
        AppTheme.Changed += ApplyColors;
        Localization.LanguageService.Changed += RefreshLabels;
    }

    private FluentToolbarButton Button(string label, Action? click = null, string icon = "")
    {
        var button = new FluentToolbarButton
        {
            Tag = label, IconId = icon, Cursor = Cursors.Hand, BackdropColor = () => AppTheme.Current.Card
        };
        if (click is not null) button.Click += (_, _) => click();
        Controls.Add(button);
        return button;
    }

    private void RefreshLabels()
    {
        AccessibleName = UiText.T("原文与译文对照");
        foreach (var button in Controls.OfType<FluentToolbarButton>())
        {
            var label = (string)button.Tag!;
            var text = button == _percent ? $"{_zoom}%" : button == _minus || button == _plus ? label : UiText.T(label);
            if (button.IconId.Length == 0) button.Text = text;
            button.AccessibleName = text;
            _tips.SetToolTip(button, text);
        }
        PerformLayout();
    }

    private void ApplyColors()
    {
        _reader.ApplyColors();
        _message.BackColor = BackColor = AppTheme.Current.Card;
        _message.ForeColor = AppTheme.Current.Muted;
        Invalidate(true);
    }

    internal void SetMessage(string text)
    {
        if (_pairs.Count != 0) SetContent([]);
        _message.Text = text;
        _message.Visible = true;
        _reader.Visible = false;
        _source.Enabled = _result.Enabled = _both.Enabled = false;
    }

    internal void SetContent(IReadOnlyList<TranslationPair> pairs)
    {
        _pairs = pairs;
        _message.Visible = false;
        _reader.Visible = true;
        _source.Enabled = _result.Enabled = _both.Enabled = pairs.Count > 0;
        Read(_paired.Selected);
    }

    private void Read(bool paired)
    {
        _paired.Selected = paired;
        _whole.Selected = !paired;
        _reader.Populate(_pairs, paired);
    }

    private void AdjustZoom(int direction)
    {
        _zoom = direction == 0 ? 100 : Math.Clamp(_zoom + direction * 10, 60, 240);
        _reader.Zoom(_zoom);
        _percent.Text = _percent.AccessibleName = $"{_zoom}%";
        _tips.SetToolTip(_percent, _percent.Text);
    }

    // The capture toolbar is painted by the parent. Cut its individual rows out of
    // the child window so both painting and mouse hits reach the toolbar beneath.
    private void UpdateClip(bool resized)
    {
        var overlap = Bounds.IntersectsWith(_rows.Main) || Bounds.IntersectsWith(_rows.Options)
            || Bounds.IntersectsWith(_rows.Message);
        if (!resized && !overlap && !_overlapsRows && Region is not null) return;
        _overlapsRows = overlap;
        if (!overlap)
        {
            FluentDrawing.ClipToRoundedBounds(this, Px(8));
            return;
        }
        using var outline = FluentDrawing.Rounded(ClientRectangle, Px(8));
        var clip = new Region(outline);
        void ExcludeRow(Rectangle row)
        {
            if (!row.IntersectsWith(Bounds)) return;
            row.Offset(-Left, -Top);
            using var path = FluentDrawing.Rounded(row, Px(8));
            clip.Exclude(path);
        }
        ExcludeRow(_rows.Main);
        ExcludeRow(_rows.Options);
        ExcludeRow(_rows.Message);
        Region = clip;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_result is null) return;
        var pad = Px(7);
        var line = Px(32);
        var width = Math.Max(1, Width - pad * 2);
        var small = Math.Min(line, width / 8);
        var percent = Math.Min(Px(56), width / 5);
        var x = Width - pad;
        void Right(Button button, int w)
        {
            x -= w;
            button.SetBounds(x, pad, w, line);
        }
        Right(_collapse, small);
        x -= Px(6);
        Right(_plus, small);
        Right(_percent, percent);
        Right(_minus, small);
        var mode = Math.Min(Px(68), Math.Max(1, (x - pad - Px(22)) / 2));
        _paired.SetBounds(pad + Px(18), pad, mode, line);
        _whole.SetBounds(_paired.Right, pad, mode, line);
        var bottom = Height - line - pad;
        var buttonWidth = Math.Min(Px(102), (width - pad) / 3);
        _result.SetBounds(Width - 2 * pad - buttonWidth, bottom, buttonWidth, line);
        _both.SetBounds(_result.Left - buttonWidth, bottom, buttonWidth, line);
        _source.SetBounds(_both.Left - buttonWidth, bottom, buttonWidth, line);
        _reader.Bounds = _message.Bounds = new Rectangle(pad, line + 2 * pad, width,
            Math.Max(1, bottom - line - 3 * pad));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_reader is null) return;
        using var line = new Pen(AppTheme.Current.Border);
        var g = e.Graphics;
        foreach (int y in new[] { _reader.Top - 1, _reader.Bottom })
            g.DrawLine(line, Px(8), y, Width - Px(8), y);
        var divider = _collapse.Left - Px(3);
        g.DrawLine(line, divider, _collapse.Top + Px(7), divider, _collapse.Bottom - Px(7));
        line.Color = AppTheme.Current.Muted;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var dot = new SolidBrush(line.Color);
        for (int i = 0; i < 3; i++)
        for (int j = 0; j < 2; j++)
            g.FillEllipse(dot, Px(11 + j * 5), Px(17 + i * 5), Px(2), Px(2));
        for (int i = 0; i < 2; i++)
            g.DrawLine(line, Width - Px(12 + i * 4), Height - Px(5), Width - Px(5), Height - Px(12 + i * 4));
    }

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        var old = Bounds;
        base.SetBoundsCore(x, y, width, height, specified);
        if (old == Bounds) return;
        UpdateClip(old.Size != Size);
        if (!IsHandleCreated || !Visible || Parent is not { } host || old.IsEmpty) return;

        // Native scrollbars and rounded child windows can leave unpainted strips behind.
        // Repaint only the exposed area, including any image viewport beneath the card.
        using var exposed = new Region(Rectangle.Inflate(old, 1, 1));
        exposed.Exclude(Rectangle.Inflate(Bounds, -Px(9), -Px(9)));
        host.Invalidate(exposed, invalidateChildren: true);
        if (_pointer.HasValue) host.Update();
    }

    internal void Arrange(Rectangle available, Rectangle anchor, Rectangle toolbar, ToolbarRows rows = default)
    {
        if (available.Width <= 0 || available.Height <= 0) return;
        if (_available == available && anchor == _lastAnchor && toolbar == _toolbar && rows == _rows) return;
        var rowsChanged = _rows != rows;
        _rows = rows;
        _available = available;
        _lastAnchor = anchor;
        _toolbar = toolbar;

        // Automatic placement avoids controls. A manual placement only respects the viewport.
        var target = _manual is { } desired ? FitInside(desired) : Place(available, anchor, toolbar, DeviceDpi / 96f);
        if (Bounds != target) Bounds = target;
        else if (rowsChanged) UpdateClip(false);
    }

    private Rectangle FitInside(Rectangle rect)
    {
        rect.Width = Math.Min(rect.Width, _available.Width);
        rect.Height = Math.Min(rect.Height, _available.Height);
        rect.X = Math.Clamp(rect.X, _available.Left, _available.Right - rect.Width);
        rect.Y = Math.Clamp(rect.Y, _available.Top, _available.Bottom - rect.Height);
        return rect;
    }

    private AnchorStyles Edges(Point p)
    {
        var edge = Px(7);
        if (p.X >= Width - Px(16) && p.Y >= Height - Px(16)) return AnchorStyles.Bottom | AnchorStyles.Right;
        return (p.X < edge ? AnchorStyles.Left : p.X >= Width - edge ? AnchorStyles.Right : AnchorStyles.None)
            | (p.Y < edge ? AnchorStyles.Top : p.Y >= Height - edge ? AnchorStyles.Bottom : AnchorStyles.None);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || _available.IsEmpty) return;
        _edges = Edges(e.Location);
        if (_edges == AnchorStyles.None && e.Y >= _reader.Top) return;
        _pointer = PointToScreen(e.Location);
        _initial = Bounds;
        Capture = true;
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture && _pointer.HasValue)
        {
            _pointer = null;
            Invalidate(true);
        }
        base.OnMouseCaptureChanged(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _pointer.HasValue) Capture = false;
        base.OnMouseUp(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_pointer is not Point start)
        {
            Cursor = Edges(e.Location) switch
            {
                AnchorStyles.Left or AnchorStyles.Right => Cursors.SizeWE,
                AnchorStyles.Top or AnchorStyles.Bottom => Cursors.SizeNS,
                AnchorStyles.None => e.Y < _reader.Top ? Cursors.SizeAll : Cursors.Default,
                (AnchorStyles.Top | AnchorStyles.Left) or (AnchorStyles.Bottom | AnchorStyles.Right) => Cursors.SizeNWSE,
                _ => Cursors.SizeNESW
            };
            return;
        }
        var delta = PointToScreen(e.Location) - (Size)start;
        var rect = _initial;
        if (_edges == AnchorStyles.None) rect.Offset(delta);
        else
        {
            var minW = Math.Min(rect.Width, Px(282));
            var minH = Math.Min(rect.Height, Px(178));
            var left = _edges.HasFlag(AnchorStyles.Left) ? Math.Clamp(rect.Left + delta.X, _available.Left, rect.Right - minW) : rect.Left;
            var top = _edges.HasFlag(AnchorStyles.Top) ? Math.Clamp(rect.Top + delta.Y, _available.Top, rect.Bottom - minH) : rect.Top;
            var right = _edges.HasFlag(AnchorStyles.Right) ? Math.Clamp(rect.Right + delta.X, rect.Left + minW, _available.Right) : rect.Right;
            var bottom = _edges.HasFlag(AnchorStyles.Bottom) ? Math.Clamp(rect.Bottom + delta.Y, rect.Top + minH, _available.Bottom) : rect.Bottom;
            rect = Rectangle.FromLTRB(left, top, right, bottom);
        }
        rect = FitInside(rect);
        _manual = rect;
        Bounds = rect;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape: _collapse.PerformClick(); return true;
            case Keys.Control | Keys.Oemplus: AdjustZoom(1); return true;
            case Keys.Control | Keys.OemMinus: AdjustZoom(-1); return true;
            case Keys.Control | Keys.D0: AdjustZoom(0); return true;
            case Keys.Control | Keys.A: _reader.ActiveCell?.SelectAll(); return true;
            case Keys.Control | Keys.C:
                if (_reader.ActiveCell is { SelectionLength: > 0 } cell) cell.Copy();
                else _result.PerformClick();
                return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            AppTheme.Changed -= ApplyColors;
            Localization.LanguageService.Changed -= RefreshLabels;
            _tips.Dispose();
        }
        base.Dispose(disposing);
    }

    internal static Rectangle Place(Rectangle work, Rectangle area, Rectangle toolbar, float scale)
    {
        int Px(int value) => (int)Math.Round(value * scale);
        var gap = Px(10);
        var safe = Rectangle.Inflate(work, -gap, -gap);
        if (safe.Width < 1 || safe.Height < 1) return work;
        var avoid = toolbar.IsEmpty ? Rectangle.Empty : Rectangle.Inflate(toolbar, gap, gap);

        // Keep the reader beside the selection whenever possible. If a toolbar cuts
        // across a candidate, fit the reader into the larger remaining vertical space.
        Rectangle Fit(Rectangle slot, int preferredWidth, bool alignRight, bool alignBottom = false)
        {
            slot = Rectangle.Intersect(slot, safe);
            if (slot.Width <= 0 || slot.Height <= 0) return Rectangle.Empty;
            var width = Math.Min(slot.Width, preferredWidth);
            var x = alignRight ? slot.Right - width : slot.Left;
            var height = Math.Min(slot.Height, width >= Px(510) ? Px(285) : Px(370));
            var y = alignBottom ? slot.Bottom - height : Math.Clamp(area.Top, slot.Top, slot.Bottom - height);
            var candidate = new Rectangle(x, y, width, height);
            if (!candidate.IntersectsWith(avoid)) return candidate;
            var above = avoid.Top - slot.Top;
            var below = slot.Bottom - avoid.Bottom;
            if (Math.Max(above, below) <= 0) return Rectangle.Empty;
            height = Math.Min(height, Math.Max(above, below));
            y = above >= below ? Math.Clamp(y, slot.Top, avoid.Top - height)
                : Math.Clamp(y, avoid.Bottom, slot.Bottom - height);
            return new Rectangle(x, y, width, height);
        }

        bool Fits(Rectangle rect) => rect.Width >= Px(248) && rect.Height >= Px(rect.Width >= Px(510) ? 125 : 225);
        var right = Fit(Rectangle.FromLTRB(area.Right + gap, safe.Top, safe.Right, safe.Bottom), Px(600), false);
        if (Fits(right)) return right;
        var left = Fit(Rectangle.FromLTRB(safe.Left, safe.Top, area.Left - gap, safe.Bottom), Px(600), true);
        if (Fits(left)) return left;
        var width = Math.Min(safe.Width, Px(680));
        var start = Math.Clamp(area.Left, safe.Left, safe.Right - width);
        var below = Fit(Rectangle.FromLTRB(start, area.Bottom + gap, safe.Right, safe.Bottom), width, false);
        if (Fits(below)) return below;
        var above = Fit(Rectangle.FromLTRB(start, safe.Top, safe.Right, area.Top - gap), width, false, true);
        if (Fits(above)) return above;
        var overlay = Fit(safe, Math.Min(Px(368), Math.Max(Px(266), safe.Width / 3)), true);
        return overlay.IsEmpty ? safe : overlay;
    }

}
