using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SnipLite.Plugin.Abstractions;

namespace SnipLite.ScrollCapture;

internal sealed class ScrollProgressPreview : ScrollCaptureOverlay
{
    private readonly string _heightLabel;
    private readonly string _keptLabel;
    private readonly ToolTip _tips = new();
    private ScrollImageStore? _store;
    private enum Gesture { None, Navigate, Top, Bottom }
    private Gesture _gesture;
    private int _dragY;
    private int _dragRow;
    internal event Action? ReviewRequested;
    internal event Action? ReviewEnded;
    private readonly Dictionary<int, Bitmap> _thumbnails = new();
    private Bitmap? _overview;
    private Bitmap? _footer;
    private int _imageWidth;
    private int _imageHeight;
    private int _stripCount;
    private Padding _edges;
    private int _lastHeight;

    internal int CapturedHeight => _imageHeight;
    internal int LatestHeight => _lastHeight;
    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int noActivate = 0x08000000;
            var parameters = base.CreateParams;
            parameters.ExStyle |= noActivate;
            return parameters;
        }
    }

    internal ScrollProgressPreview(IPluginHost host)
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        Text = new PluginText("Capture progress", "长截图进度", "長截圖進度").Get(host.Language);
        _heightLabel = new PluginText("Captured {0:N0} px", "已截 {0:N0} 像素", "已截 {0:N0} 像素").Get(host.Language);
        _keptLabel = new PluginText("Keep {0:N0} px", "保留 {0:N0} 像素", "保留 {0:N0} 像素").Get(host.Language);
        _tips.SetToolTip(this, new PluginText("Click to review. Drag the top or bottom grip to trim.",
            "点击定位，拖动上下手柄调整保留范围", "點擊定位，拖動上下把手調整保留範圍").Get(host.Language));
        host.StyleWindow(this);
    }

    private int Px(int logical) => (int)Math.Round(logical * DeviceDpi / 96f);

    private Rectangle ImageArea => new(Px(9), Px(42), Math.Max(1, ClientSize.Width - Px(18)),
        Math.Max(1, ClientSize.Height - Px(80)));

    internal Rectangle ImageBounds
    {
        get
        {
            var area = ImageArea;
            var scale = Math.Min(area.Width / (double)_imageWidth, area.Height / (double)_imageHeight);
            var width = Math.Max(1, (int)Math.Round(_imageWidth * scale));
            var height = Math.Max(1, (int)Math.Round(_imageHeight * scale));
            return new Rectangle(area.Left + (area.Width - width) / 2, area.Top, width, height);
        }
    }

    internal void UpdateImage(ScrollImageStore store, Bitmap? latestFrame)
    {
        _store = store;
        _imageWidth = store.Width;
        _imageHeight = store.Height;
        _stripCount = store.Count;
        _edges = store.FixedEdges;
        _lastHeight = _stripCount > 1 ? store.PreviewStrip(_stripCount - 1).Height : 0;
        AccessibleName = string.Format(_heightLabel, _imageHeight);

        _overview?.Dispose();
        _overview = null;
        _footer?.Dispose();
        _footer = null;
        for (var index = 0; index < _stripCount; index++)
        {
            var last = index == _stripCount - 1;
            var needsFooter = last && _edges.Bottom > 0;
            if (_thumbnails.ContainsKey(index) && !needsFooter) continue;
            var (height, path) = store.PreviewStrip(index);
            using var cached = last && latestFrame is not null ? null : new Bitmap(path);
            var source = cached ?? latestFrame!;
            if (!_thumbnails.ContainsKey(index))
                _thumbnails.Add(index, Reduce(source, height, index == 0 ? 0 : _edges.Bottom));
            if (needsFooter) _footer = Reduce(source, _edges.Bottom, 0);
        }

        foreach (var index in _thumbnails.Keys.Where(index => index >= _stripCount).ToArray())
        {
            _thumbnails[index].Dispose();
            _thumbnails.Remove(index);
        }
        Invalidate();
    }

    private static Bitmap Reduce(Bitmap source, int height, int skipBottom)
    {
        var scale = Math.Min(1.0, 320.0 / source.Width);
        var thumbnail = new Bitmap(Math.Max(1, (int)Math.Round(source.Width * scale)),
            Math.Max(1, (int)Math.Round(height * scale)), PixelFormat.Format32bppPArgb);
        try
        {
            using var graphics = Graphics.FromImage(thumbnail);
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            graphics.DrawImage(source, new Rectangle(Point.Empty, thumbnail.Size), 0, source.Height - height - skipBottom,
                source.Width, height, GraphicsUnit.Pixel);
            return thumbnail;
        }
        catch { thumbnail.Dispose(); throw; }
    }

    private Bitmap ComposeOverview(Size size)
    {
        var overview = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        try
        {
            using var graphics = Graphics.FromImage(overview);
            graphics.Clear(Color.White);
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            var scale = size.Width / (float)_imageWidth;
            int Row(int row) => (int)Math.Round(row * (double)size.Height / _imageHeight);
            var top = 0;
            for (var index = 0; index < _stripCount; index++)
            {
                var height = _store!.PreviewStrip(index).Height;
                var bottom = top + height - (index == 0 ? _edges.Bottom : 0);
                var y = Row(top);
                if (Row(bottom) > y)
                {
                    var left = index == 0 ? 0 : _edges.Left * scale;
                    var right = index == 0 ? size.Width : size.Width - _edges.Right * scale;
                    graphics.SetClip(RectangleF.FromLTRB(left, y, right, Row(bottom)));
                    graphics.DrawImage(_thumbnails[index], new Rectangle(0, y, size.Width, Row(top + height) - y));
                }
                top = bottom;
            }
            if (_footer is not null && Row(top) < size.Height)
            {
                graphics.ResetClip();
                graphics.DrawImage(_footer, new Rectangle(0, Row(top), size.Width, size.Height - Row(top)));
            }
            return overview;
        }
        catch { overview.Dispose(); throw; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var palette = ScrollPalette.For(this);
        var graphics = e.Graphics;
        graphics.Clear(palette.Card);
        using var border = new Pen(palette.Border);
        graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        if (_store is null) return;

        var area = ImageArea;
        var imageBounds = ImageBounds;
        var width = imageBounds.Width;
        var x = imageBounds.Left;
        var scale = imageBounds.Height / (float)_imageHeight;
        TextRenderer.DrawText(graphics, AccessibleName, Font, new Rectangle(area.X, Px(6), area.Width, Px(25)),
            palette.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(graphics, string.Format(_keptLabel, _store.KeepBottom - _store.KeepTop), Font,
            new Rectangle(area.X, area.Bottom + Px(12), area.Width, Px(21)),
            palette.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        var state = graphics.Save();
        graphics.SetClip(imageBounds);
        if (_overview?.Size != imageBounds.Size)
        {
            _overview?.Dispose();
            _overview = ComposeOverview(imageBounds.Size);
        }
        graphics.DrawImageUnscaled(_overview, imageBounds.Location);

        var view = new RectangleF(x, area.Top + _store.ViewTop * scale, width, _store.FrameHeight * scale);
        using var tint = new SolidBrush(Color.FromArgb(76, 90, 183, 255));
        using var line = new Pen(Color.FromArgb(41, 150, 240), Math.Max(1, Px(2)));
        graphics.FillRectangle(tint, view);
        graphics.DrawRectangle(line, view.X, view.Y, view.Width - 1, Math.Max(1, view.Height - 1));
        using var excluded = new SolidBrush(Color.FromArgb(155, 20, 25, 32));
        graphics.FillRectangle(excluded, x, area.Top, width, _store.KeepTop * scale);
        graphics.FillRectangle(excluded, x, area.Top + _store.KeepBottom * scale, width, (_imageHeight - _store.KeepBottom) * scale);
        graphics.Restore(state);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        DrawGrip(true);
        DrawGrip(false);

        void DrawGrip(bool top)
        {
            var target = Grip(top);
            var centerX = target.X + target.Width / 2;
            var centerY = target.Y + target.Height / 2;
            var edge = top ? target.Bottom : target.Top;
            var thickness = Px(1);
            using var brush = new SolidBrush(palette.Accent);
            graphics.FillRectangle(brush, x, top ? edge : edge - thickness, width, thickness);
            using var notch = new SolidBrush(palette.OnAccent);
            FillPill(brush, Px(30), Px(8));
            FillPill(notch, Px(12), Px(2));

            void FillPill(Brush fill, float w, float h)
            {
                var rect = new RectangleF(centerX - w / 2, centerY - h / 2, w, h);
                using var path = ScrollDrawing.Rounded(rect, h / 2);
                graphics.FillPath(fill, path);
            }
        }
    }

    private RectangleF Grip(bool top)
    {
        var image = ImageBounds;
        var row = top ? _store!.KeepTop : _store!.KeepBottom;
        var y = image.Top + (int)Math.Round(row * (double)image.Height / _imageHeight);
        var width = Px(40);
        var height = Px(12);
        return new RectangleF(image.Left + (image.Width - width) / 2f, top ? y - height : y, width, height);
    }

    private Gesture Hit(Point point)
    {
        if (_store is null) return Gesture.None;
        if (Grip(true).Contains(point)) return Gesture.Top;
        if (Grip(false).Contains(point)) return Gesture.Bottom;
        return ImageArea.Contains(point) && point.Y < ImageBounds.Bottom ? Gesture.Navigate : Gesture.None;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || _store is null) return;
        _gesture = Hit(e.Location);
        if (_gesture == Gesture.None) return;
        _dragY = e.Y;
        _dragRow = _gesture == Gesture.Top ? _store.KeepTop : _store.KeepBottom;
        Capture = true;
        UpdateGesture(e.Y);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_gesture != Gesture.None) UpdateGesture(e.Y);
        else Cursor = Hit(e.Location) switch
        {
            Gesture.Top or Gesture.Bottom => Cursors.SizeNS,
            Gesture.Navigate => Cursors.Hand,
            _ => Cursors.Default
        };
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || _gesture == Gesture.None) return;
        UpdateGesture(e.Y);
        _gesture = Gesture.None;
        Capture = false;
        if (!ClientRectangle.Contains(e.Location)) ReviewEnded?.Invoke();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_gesture == Gesture.None) ReviewEnded?.Invoke();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && _gesture != Gesture.None)
        {
            _gesture = Gesture.None;
            ReviewEnded?.Invoke();
        }
    }

    private void UpdateGesture(int y)
    {
        if (_store is null) return;
        var image = ImageBounds;
        var rowsPerPixel = _imageHeight / (double)image.Height;
        int focus;
        if (_gesture == Gesture.Navigate)
            focus = (int)Math.Round((y - image.Top) * rowsPerPixel);
        else
        {
            var top = _gesture == Gesture.Top;
            _store.Trim(top, _dragRow + (int)Math.Round((y - _dragY) * rowsPerPixel));
            focus = top ? _store.KeepTop : _store.KeepBottom;
        }
        _store.MoveView(focus - _store.FrameHeight / 2);
        ReviewRequested?.Invoke();
        Invalidate();
    }

    internal static Rectangle? FindBounds(Rectangle selection, Rectangle toolbar, IEnumerable<Rectangle> workAreas, int dpi)
    {
        int Scale(int value) => (int)Math.Round(value * dpi / 96f);
        var gap = Scale(9);
        var width = Scale(194);
        var minimumHeight = Scale(142);
        var maximumHeight = Math.Max(Scale(410), selection.Height);
        var areas = workAreas.ToArray();
        foreach (var placeRight in new[] { true, false })
        foreach (var area in areas)
        {
            var x = placeRight ? Math.Max(area.Left, selection.Right + gap) : Math.Min(area.Right, selection.Left - gap) - width;
            if (x < area.Left || x + width > area.Right) continue;
            var column = new Rectangle(x, area.Top, width, area.Height);
            var blocked = Rectangle.Intersect(column, Rectangle.Inflate(toolbar, gap, gap));
            var slots = blocked.IsEmpty
                ? new[] { column }
                : new[] { Rectangle.FromLTRB(x, area.Top, x + width, blocked.Top), Rectangle.FromLTRB(x, blocked.Bottom, x + width, area.Bottom) };
            foreach (var slot in slots.Where(slot => slot.Height >= minimumHeight)
                         .OrderBy(slot => Math.Abs(selection.Top - Math.Clamp(selection.Top, slot.Top, slot.Bottom - minimumHeight))))
            {
                var height = Math.Min(maximumHeight, slot.Height);
                var y = Math.Clamp(selection.Top, slot.Top, slot.Bottom - height);
                return new Rectangle(x, y, width, height);
            }
        }
        foreach (var placeBelow in new[] { true, false })
        foreach (var area in areas)
        {
            var top = placeBelow ? Math.Max(area.Top, selection.Bottom + gap) : area.Top;
            var bottom = placeBelow ? area.Bottom : Math.Min(area.Bottom, selection.Top - gap);
            if (bottom - top < minimumHeight || area.Width < width) continue;
            var height = Math.Min(maximumHeight, bottom - top);
            var y = placeBelow ? top : bottom - height;
            var preferredX = Math.Clamp(selection.Right - width, area.Left, area.Right - width);
            var avoid = Rectangle.Inflate(toolbar, gap, gap);
            foreach (var x in new[] { preferredX, avoid.Right, avoid.Left - width })
            {
                var candidate = new Rectangle(x, y, width, height);
                if (area.Contains(candidate) && !avoid.IntersectsWith(candidate)) return candidate;
            }
        }
        return null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tips.Dispose();
            _overview?.Dispose();
            _footer?.Dispose();
            foreach (var thumbnail in _thumbnails.Values) thumbnail.Dispose();
            _thumbnails.Clear();
        }
        base.Dispose(disposing);
    }
}
