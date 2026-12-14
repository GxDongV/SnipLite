using System.Drawing.Drawing2D;

namespace SnipLite;

/// <summary>One radio group with a responsive preview surface for each choice.</summary>
internal sealed class FluentPreviewGrid : Panel
{
    private readonly Tile[] _tiles;
    private readonly System.Windows.Forms.Timer _animation = new() { Interval = 32 };
    private Tile? _playing;
    private long _start;
    private int _columns;

    internal FluentPreviewGrid(string[] labels, int selected, Action<int, Graphics, Rectangle, int> draw, Action<int> changed)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(labels.Length);
        _tiles = new Tile[labels.Length];
        TabStop = false;
        Margin = new Padding(0, 0, 0, 8);
        Dock = DockStyle.Top;
        AccessibleRole = AccessibleRole.Grouping;
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var tile = _tiles[i] = new Tile(index, this, draw)
            {
                Text = labels[i], AccessibleName = labels[i], TabIndex = i
            };
            Controls.Add(tile);
            tile.Checked = selected == i;
            tile.CheckedChanged += (_, _) =>
            {
                if (tile.Checked) changed(index);
            };
        }
        _animation.Tick += (_, _) =>
        {
            if (_playing == null || Elapsed >= 640) Stop();
            else _playing.Invalidate();
        };
        VisibleChanged += (_, _) => { if (!Visible) Stop(); };
        SizeChanged += (_, _) => Arrange();
        DpiChangedAfterParent += (_, _) => Arrange();
        FontChanged += (_, _) => Arrange();
        HandleCreated += (_, _) => Arrange();
        Arrange();
    }

    private int Elapsed => (int)(Environment.TickCount64 - _start);

    private void Stop()
    {
        _animation.Stop();
        var tile = _playing;
        _playing = null;
        tile?.Invalidate();
    }

    private void Play(Tile tile)
    {
        Stop();
        _playing = tile;
        _start = Environment.TickCount64;
        _animation.Start();
        tile.Invalidate();
    }

    private int Px(int value) => LogicalToDeviceUnits(value);

    private void Arrange()
    {
        if (Width <= 0) return;
        int gap = Px(8);
        _columns = Math.Clamp((Width + gap) / Px(180), 1, Math.Min(_tiles.Length, 3));
        int h = Math.Max(Px(30), Font.Height + Px(10)) + Px(78);
        int bottom = 0;
        for (int i = 0; i < _tiles.Length; ++i)
        {
            var col = i % _columns;
            var row = i / _columns;
            var left = (Width + gap) * col / _columns;
            bool fullRow = _columns > 1 && col == 0 && i == _tiles.Length - 1;
            int right = fullRow ? Width : (Width + gap) * (col + 1) / _columns - gap;
            var tile = _tiles[i];
            tile.Compact = fullRow;
            tile.Bounds = new Rectangle(left, row * (h + gap), Math.Max(1, right - left),
                fullRow ? Math.Max(Px(42), Font.Height + Px(16)) : h);
            bottom = tile.Bottom;
        }
        if (Height != bottom) Height = bottom;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _animation.Dispose();
        base.Dispose(disposing);
    }

    private sealed class Tile : RadioButton
    {
        private readonly FluentPreviewGrid _grid;
        private readonly Action<int, Graphics, Rectangle, int> _draw;
        private readonly int _index;
        private bool _hover;
        internal bool Compact;

        internal Tile(int index, FluentPreviewGrid grid, Action<int, Graphics, Rectangle, int> draw)
        {
            _index = index;
            _grid = grid;
            _draw = draw;
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            AutoSize = false;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.RadioButton;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            _grid.Play(this);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            if (_grid._playing == this) _grid.Stop();
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!IsDisposed) _grid.Play(this);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int step = keyData switch
            {
                Keys.Left => -1, Keys.Right => 1,
                Keys.Up => -_grid._columns, Keys.Down => _grid._columns,
                _ => 0
            };
            if (step == 0) return base.ProcessCmdKey(ref msg, keyData);
            var tile = _grid._tiles[Math.Clamp(_index + step, 0, _grid._tiles.Length - 1)];
            tile.Focus();
            tile.PerformClick();
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int Px(int n) => LogicalToDeviceUnits(n);
            var g = e.Graphics;
            var p = AppTheme.Current;
            g.Clear(p.Window);
            if (Width < Px(28) || Height < Px(24)) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var inset = Checked ? Px(1) : 1;
            var bounds = Rectangle.Inflate(ClientRectangle, -inset, -inset);
            using var shape = FluentDrawing.Rounded(bounds, Px(8));
            var state = g.Save();
            g.SetClip(shape, CombineMode.Intersect);
            var active = Checked || _hover;
            using var brush = new SolidBrush(FluentDrawing.ButtonSurface(p.Card, Checked, _hover, false));
            g.FillRectangle(brush, bounds);
            var header = Compact ? Height : Height - Px(78);
            var foreground = active && p.HighContrast ? p.OnAccent : p.Text;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Px(12), 0, Width - Px(44), header),
                foreground, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            var mark = new Rectangle(Width - Px(28), (header - Px(16)) / 2, Px(16), Px(16));
            if (Checked)
            {
                using var accent = new SolidBrush(p.Accent);
                g.FillEllipse(accent, mark);
                FluentIcons.Draw(g, "check", Rectangle.Inflate(mark, -Px(2), -Px(2)), p.OnAccent);
            }
            else
            {
                using var outline = new Pen(p.Muted, Math.Max(1, Px(1)));
                g.DrawEllipse(outline, mark);
            }
            var preview = Compact ? new Rectangle(Width / 2, 2, Width / 2 - Px(42), Height - 4)
                : new Rectangle(0, header, Width, Height - header);
            if (preview.Width > 0 && preview.Height > 0)
            {
                g.SetClip(preview, CombineMode.Intersect);
                _draw(_index, g, preview, _grid._playing == this ? _grid.Elapsed : -1);
            }
            g.Restore(state);
            using var border = new Pen(Checked || _hover ? p.Accent : p.Border, Checked ? Px(2) : 1);
            g.DrawPath(border, shape);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(bounds, -Px(4), -Px(4)));
        }
    }
}
