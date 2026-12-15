using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SnipLite.Plugin.Abstractions;

namespace SnipLite.ScrollCapture;

internal sealed class ScrollProgressPreview : ScrollCaptureOverlay
{
    private readonly string _heightLabel;
    private readonly string _keptLabel;
    private readonly string _followLabel;
    private readonly ToolTip _tips = new();
    private ScrollImageStore? _store;
    private enum Gesture { None, Navigate, Top, Bottom, Follow }
    private Gesture _gesture;
    private int _dragY;
    private int _pointerY;
    private int _dragRow;
    private int _wheelRemainder;
    private readonly TrimWheel _trimWheel = new();
    private Point? _wheelAnchor;
    private Gesture _activeGrip;
    internal int? TrimRow => _activeGrip switch
    {
        Gesture.Top => _store?.KeepTop,
        Gesture.Bottom => _store?.KeepBottom,
        _ => null
    };
    internal event Action? ReviewRequested;
    internal event Action? ReviewEnded;
    private readonly Dictionary<ScrollImageStore.Strip, Bitmap> _thumbnails = new();
    private Bitmap? _overview;
    private int _imageWidth;
    private int _imageHeight;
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
        _followLabel = new PluginText("Locked · Follow latest", "底部已锁定 · 跟随最新", "底部已鎖定 · 跟隨最新").Get(host.Language);
        _tips.SetToolTip(this, new PluginText("Scroll to review. Hover over a grip and scroll to trim. Keep the pointer still and scroll faster to accelerate. Use ↑ / ↓ when paused.",
            "滚动缩略图回看，拖动手柄裁剪。指向手柄即可滚轮裁剪，保持鼠标位置快滚可加速。暂停后可用 ↑ / ↓ 微调。",
            "捲動縮圖回看，拖曳把手裁剪。指向把手即可用滾輪裁剪，保持滑鼠位置快捲可加速。暫停後可用 ↑ / ↓ 微調。").Get(host.Language));
        host.StyleWindow(this);
    }

    private int Px(int logical) => (int)Math.Round(logical * DeviceDpi / 96f);

    private Rectangle ImageArea => new(Px(9), Px(42), Math.Max(1, ClientSize.Width - Px(18)),
        Math.Max(1, ClientSize.Height - Px(80)));

    private Rectangle Footer => new(ImageArea.X, ImageArea.Bottom + Px(12), ImageArea.Width, Px(21));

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
        _lastHeight = store.Count > 1 ? store.Latest.Height : 0;
        AccessibleName = string.Format(_heightLabel, _imageHeight);

        _overview?.Dispose();
        _overview = null;
        // Strip identity survives inserts at the top and undo at either end.
        var active = store.Strips.ToHashSet();
        foreach (var strip in _thumbnails.Keys.Where(s => !active.Contains(s)).ToArray())
        {
            _thumbnails[strip].Dispose();
            _thumbnails.Remove(strip);
        }
        foreach (var strip in store.Strips)
        {
            if (_thumbnails.ContainsKey(strip)) continue;
            using var cached = strip == store.Latest && latestFrame is not null ? null : new Bitmap(strip.Path);
            var source = cached ?? latestFrame!;
            var start = strip.Side == ScrollImageStore.Side.Bottom ? source.Height - strip.StoredHeight : 0;
            _thumbnails.Add(strip, Reduce(source, strip.StoredHeight, start));
        }
        Invalidate();
    }

    private static Bitmap Reduce(Bitmap source, int height, int start)
    {
        var scale = Math.Min(1.0, 320.0 / source.Width);
        var thumbnail = new Bitmap(Math.Max(1, (int)Math.Round(source.Width * scale)),
            Math.Max(1, (int)Math.Round(height * scale)), PixelFormat.Format32bppPArgb);
        try
        {
            using var graphics = Graphics.FromImage(thumbnail);
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            // Sample the edge pixels instead of transparent black at strip seams.
            using var edges = new ImageAttributes();
            edges.SetWrapMode(WrapMode.TileFlipXY);
            graphics.DrawImage(source, new Rectangle(Point.Empty, thumbnail.Size), 0, start,
                source.Width, height, GraphicsUnit.Pixel, edges);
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
            DrawStrips(graphics, new Rectangle(Point.Empty, size), 0, _imageHeight);
            return overview;
        }
        catch { overview.Dispose(); throw; }
    }

    // The live preview can paint from the in-memory strips while native rows load.
    internal void DrawStrips(Graphics graphics, Rectangle target, int firstRow, int rows)
    {
        var scale = target.Width / (float)_imageWidth;
        int Row(int row) => target.Top + (int)Math.Round((row - firstRow) * (double)target.Height / rows);
        foreach (var (strip, origin, clip) in _store!.Layout(firstRow, firstRow + rows))
        {
            var top = Math.Max(target.Top, Row(clip.Top));
            var bottom = Math.Min(target.Bottom, Row(clip.Bottom));
            if (bottom <= top) continue;
            var state = graphics.Save();
            graphics.SetClip(RectangleF.FromLTRB(target.Left + clip.Left * scale, top,
                target.Left + clip.Right * scale, bottom), CombineMode.Intersect);
            var y = Row(origin);
            graphics.DrawImage(_thumbnails[strip], new Rectangle(target.Left, y, target.Width, Row(origin + strip.StoredHeight) - y));
            graphics.Restore(state);
        }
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
        var kept = string.Format(_keptLabel, _store.KeepBottom - _store.KeepTop);
        TextRenderer.DrawText(graphics, _store.FollowsLatest ? AccessibleName : kept, Font, new Rectangle(area.X, Px(6), area.Width, Px(25)),
            palette.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(graphics, _store.FollowsLatest ? kept : _followLabel, Font, Footer,
            _store.FollowsLatest ? palette.Muted : palette.Accent, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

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
            var active = _activeGrip == (top ? Gesture.Top : Gesture.Bottom);
            FillPill(brush, Px(active ? 38 : 30), Px(active ? 10 : 8));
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
        if (!_store.FollowsLatest && Footer.Contains(point)) return Gesture.Follow;
        if (Grip(true).Contains(point)) return Gesture.Top;
        if (Grip(false).Contains(point)) return Gesture.Bottom;
        return ImageArea.Contains(point) && point.Y < ImageBounds.Bottom ? Gesture.Navigate : Gesture.None;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || _store is null) return;
        _gesture = Hit(e.Location);
        ResetWheel();
        SelectGrip(_gesture);
        if (_gesture == Gesture.None) return;
        if (_gesture == Gesture.Follow)
        {
            _gesture = Gesture.None;
            _store.Trim(false, _store.Height);
            EndPreview();
            return;
        }
        _dragY = e.Y;
        _dragRow = _gesture == Gesture.Top ? _store.KeepTop : _store.KeepBottom;
        Capture = true;
        UpdateGesture(e.Y);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_gesture != Gesture.None) UpdateGesture(e.Y);
        else Cursor = WheelTarget(e.Location) switch
        {
            Gesture.Top or Gesture.Bottom => Cursors.SizeNS,
            Gesture.Navigate or Gesture.Follow => Cursors.Hand,
            _ => Cursors.Default
        };
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (HandleWheel(e.Location, e.Delta) && e is HandledMouseEventArgs wheel) wheel.Handled = true;
    }

    private void ResetWheel()
    {
        _wheelAnchor = null;
        _trimWheel.Reset();
        _wheelRemainder = 0;
    }

    private Gesture WheelTarget(Point pointer)
    {
        // The grip moves under a stationary pointer. Only deliberate pointer movement
        // should retarget the wheel, even after the acceleration window expires.
        if (_wheelAnchor is Point anchor)
        {
            int tolerance = Px(8);
            if (Math.Abs(pointer.X - anchor.X) <= tolerance && Math.Abs(pointer.Y - anchor.Y) <= tolerance)
                return _activeGrip;
            ResetWheel();
        }
        return Hit(pointer);
    }

    internal bool HandleWheel(Point pointer, int delta)
    {
        if (_store is null || _gesture == Gesture.Navigate || delta == 0) return false;
        if (_gesture == Gesture.None)
        {
            if (!ClientRectangle.Contains(pointer)) return false;
            var target = WheelTarget(pointer);
            if (target is Gesture.None or Gesture.Follow) return false;
            SelectGrip(target);
            if (target == Gesture.Navigate)
            {
                _wheelRemainder += delta * Math.Max(1, _store.FrameHeight / 6);
                int offset = _wheelRemainder / SystemInformation.MouseWheelScrollDelta;
                _wheelRemainder %= SystemInformation.MouseWheelScrollDelta;
                if (offset != 0) ReviewAt(_store.ViewTop - offset);
                return true;
            }
            _wheelAnchor ??= pointer;
        }

        if (TrimRow is not int row) return false;
        bool top = _activeGrip == Gesture.Top;
        bool trimming = top ? delta < 0 : delta > 0;
        // Slow down as the grips approach each other. When restoring, use the full
        // travel of this grip and let the store clamp the result at the image edge.
        int speedRange = trimming ? _store.KeepBottom - _store.KeepTop :
            top ? _store.KeepBottom : _store.Height - _store.KeepTop;
        var rows = _trimWheel.Advance(delta, Environment.TickCount64, speedRange);
        if (rows == 0) return true;
        TrimAndReview(row - rows);
        if (_gesture != Gesture.None)
        {
            // Preserve the wheel adjustment across the next drag event and button release.
            _dragY = _pointerY;
            _dragRow = TrimRow!.Value;
            _wheelAnchor = pointer;
        }
        return true;
    }

    private void SelectGrip(Gesture gesture)
    {
        var next = gesture is Gesture.Top or Gesture.Bottom ? gesture : Gesture.None;
        if (_activeGrip != next) _wheelRemainder = 0;
        _activeGrip = next;
    }

    internal bool NudgeGrip(int rows)
    {
        if (TrimRow is not int row || _gesture != Gesture.None) return false;
        TrimAndReview(row + rows);
        return true;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || _gesture == Gesture.None) return;
        UpdateGesture(e.Y);
        _gesture = Gesture.None;
        Capture = false;
        if (!ClientRectangle.Contains(e.Location)) EndPreview();
        else if (_wheelAnchor.HasValue) _wheelAnchor = e.Location;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_gesture == Gesture.None) EndPreview();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && _gesture != Gesture.None)
        {
            _gesture = Gesture.None;
            EndPreview();
        }
    }

    private void EndPreview()
    {
        ResetWheel();
        SelectGrip(Gesture.None);
        ReviewEnded?.Invoke();
        Invalidate();
    }

    private void UpdateGesture(int y)
    {
        if (_store is null) return;
        _pointerY = y;
        var image = ImageBounds;
        var rowsPerPixel = _imageHeight / (double)image.Height;
        if (_gesture == Gesture.Navigate)
            ReviewAt((int)Math.Round((y - image.Top) * rowsPerPixel) - _store.FrameHeight / 2);
        else
            TrimAndReview(_dragRow + (int)Math.Round((y - _dragY) * rowsPerPixel));
    }

    private void TrimAndReview(int row)
    {
        if (_store is null) return;
        _store.Trim(_activeGrip == Gesture.Top, row);
        if (TrimRow is int focus) ReviewAt(focus - _store.FrameHeight / 2);
    }

    private void ReviewAt(int top)
    {
        if (_store is null) return;
        _store.MoveView(top);
        ReviewRequested?.Invoke();
        Invalidate();
    }

    internal static Rectangle? FindBounds(Rectangle selection, Rectangle toolbar, IEnumerable<Rectangle> workAreas, int dpi,
        bool paused = false)
    {
        int Scale(int value) => (int)Math.Round(value * dpi / 96f);
        var gap = Scale(9);
        var width = Scale(194);
        var minimumHeight = Scale(142);
        var maximumHeight = Math.Max(Scale(410), selection.Height);
        var areas = PreferredWorkAreas(selection, workAreas).ToArray();
        foreach (var area in areas)
        {
            var bounds = Beside(area, true) ?? Beside(area, false) ?? AboveOrBelow(area, true) ?? AboveOrBelow(area, false);
            if (bounds.HasValue) return bounds;
        }
        if (paused)
        {
            foreach (var area in areas)
            {
                var slot = Rectangle.Intersect(area, selection);
                slot.Inflate(-gap, -gap);
                if (slot.Width < width || slot.Height < minimumHeight) continue;
                var overlay = new Rectangle(slot.Right - width, slot.Top, width, Math.Min(slot.Height, maximumHeight));
                if (!toolbar.IntersectsWith(overlay)) return overlay;
            }
        }
        return null;

        Rectangle? Beside(Rectangle area, bool placeRight)
        {
            var x = placeRight ? Math.Max(area.Left, selection.Right + gap) : Math.Min(area.Right, selection.Left - gap) - width;
            if (x < area.Left || x + width > area.Right) return null;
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
            return null;
        }

        Rectangle? AboveOrBelow(Rectangle area, bool placeBelow)
        {
            var top = placeBelow ? Math.Max(area.Top, selection.Bottom + gap) : area.Top;
            var bottom = placeBelow ? area.Bottom : Math.Min(area.Bottom, selection.Top - gap);
            if (bottom - top < minimumHeight || area.Width < width) return null;
            var height = Math.Min(maximumHeight, bottom - top);
            var y = placeBelow ? top : bottom - height;
            var preferredX = Math.Clamp(selection.Right - width, area.Left, area.Right - width);
            var avoid = Rectangle.Inflate(toolbar, gap, gap);
            foreach (var x in new[] { preferredX, avoid.Right, avoid.Left - width })
            {
                var candidate = new Rectangle(x, y, width, height);
                if (area.Contains(candidate) && !avoid.IntersectsWith(candidate)) return candidate;
            }
            return null;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tips.Dispose();
            _overview?.Dispose();
            foreach (var thumbnail in _thumbnails.Values) thumbnail.Dispose();
            _thumbnails.Clear();
        }
        base.Dispose(disposing);
    }
}
