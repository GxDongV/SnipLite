using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace SnipLite.Plugins;

internal sealed partial class PluginImagePreview
{
    private Bitmap? _overlay;
    private Bitmap? _workingLayer;
    private (Rectangle Bounds, int Count, TextShape? Editing)? _overlayKey;
    private (Point Point, bool Shift)? _lastMove;
    private Shape? _selected;
    private Shape? _draft;
    private readonly StrokeSampler _strokeSampler = new();
    private Point _start;
    private sealed record Drag(Shape Original, RectangleF Bounds, int Handle, bool Duplicate);
    private Drag? _drag;
    private Color _penColor = AnnotationBar.Palette[3];
    private Color _markerColor = AnnotationBar.Palette[6];
    private TextBox? _textBox;
    private TextShape? _editing;
    private Font? _editorFont;

    private Bitmap CloneCurrent() => Current.Clone(new Rectangle(Point.Empty, Current.Size), PixelFormat.Format32bppArgb);

    private Bitmap Composite()
    {
        if (!_cropPanel.Valid) throw new InvalidOperationException(UiText.T("宽高无效或超出图片范围"));
        var area = _cropPanel.Selection?.Bounds ?? _retained;
        var result = area == _retained ? CloneCurrent() : _input.Image.Clone(area, PixelFormat.Format32bppArgb);
        try
        {
            if (_translation?.Layer is { } translated)
            {
                using var background = Graphics.FromImage(result);
                background.DrawImageUnscaled(translated, 0, 0);
            }
            if (_shapes.Count == 0) return result;
            var bounds = AnnotationGeometry.LayerBounds(area, _shapes, null);
            using var layer = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            AnnotationRenderer.RenderLayer(layer, bounds, _input.Image, _shapes);
            using var graphics = Graphics.FromImage(result);
            graphics.DrawImageUnscaled(layer, bounds.X - area.X, bounds.Y - area.Y);
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    private Point ToImage(Point client)
    {
        var local = _viewport.ImagePoint(client);
        return new Point(_retained.Left + Math.Clamp((int)local.X, 0, _retained.Width - 1),
            _retained.Top + Math.Clamp((int)local.Y, 0, _retained.Height - 1));
    }

    private Matrix ViewTransform(Rectangle bounds)
    {
        var sx = bounds.Width / (float)_retained.Width;
        var sy = bounds.Height / (float)_retained.Height;
        return new Matrix(sx, 0, 0, sy, bounds.Left - _retained.Left * sx, bounds.Top - _retained.Top * sy);
    }

    private RectangleF BoundsOf(Shape shape)
    {
        using var graphics = Graphics.FromImage(_measure);
        return AnnotationGeometry.Bounds(shape, graphics);
    }
    private readonly Bitmap _measure = new(1, 1);

    private Point[] Handles(Shape shape, RectangleF bounds) => shape is ArrowShape arrow
        ? [arrow.Start, arrow.End] : AnnotationGeometry.Anchors(Rectangle.Round(bounds)).ToArray();

    private void DrawOverlay(Graphics graphics, Rectangle bounds, Rectangle clip)
    {
        _translation?.DrawHighlight(graphics, bounds);
        if (_translation?.DisplayLayer is { } translated)
            ZoomImageViewport.DrawVisible(graphics, translated, bounds, _viewport.ClientRectangle);
        if (_shapes.Count == 0 && _draft is null && _document is null)
        {
            // An empty editor has no cached marks, selection or draft to composite.
            _overlay?.Dispose();
            _overlay = null;
            _overlayKey = null;
            _workingLayer?.Dispose();
            _workingLayer = null;
            return;
        }
        using var transform = ViewTransform(bounds);
        var replacing = _drag is { Duplicate: false } ? _shapes.IndexOf(_selected!) : -1;
        var count = replacing < 0 ? _shapes.Count : replacing;
        var committed = CommittedLayer(bounds, transform, count);
        if (_draft is not null || _document is not null)
        {
            var frame = ZoomImageViewport.Surface(ref _workingLayer, _viewport.ClientSize);
            using (var layer = Graphics.FromImage(frame))
            {
                // Restore the dirty pixels including transparent holes before each gesture frame.
                layer.SetClip(clip);
                layer.CompositingMode = CompositingMode.SourceCopy;
                if (committed is null) layer.FillRectangle(Brushes.Transparent, clip);
                else layer.DrawImage(committed, clip, clip, GraphicsUnit.Pixel);
                layer.CompositingMode = CompositingMode.SourceOver;
                PrepareLayer(layer, transform);
                _draft?.Render(layer, _input.Image);
                // A moved shape stays below all later marks, including erasers.
                if (replacing >= 0)
                    for (var i = replacing + 1; i < _shapes.Count; i++)
                        _shapes[i].Render(layer, _input.Image);
                _document?.DrawSelection(layer, _retained.Location, _anchor, _end, Bar.Accent, 1);
            }
            committed = frame;
        }
        if (committed is not null) graphics.DrawImage(committed, clip, clip, GraphicsUnit.Pixel);
        if (_selected is null || _textBox is not null || _draft is not null) return;
        var box = BoundsOf(_selected);
        var handles = Handles(_selected, box);
        transform.TransformPoints(handles);
        using var pen = new Pen(Bar.Accent, Math.Max(1, Px(1)));
        if (_selected is not ArrowShape)
        {
            pen.DashStyle = DashStyle.Dash;
            graphics.DrawRectangle(pen, RectShape.Normalize(handles[0], handles[^1]));
            pen.DashStyle = DashStyle.Solid;
        }
        foreach (var point in handles)
        {
            var grip = new Rectangle(point.X - Px(4), point.Y - Px(4), Px(8), Px(8));
            graphics.FillRectangle(Brushes.White, grip);
            graphics.DrawRectangle(pen, grip);
        }
    }

    private void PrepareLayer(Graphics layer, Matrix transform)
    {
        layer.SmoothingMode = SmoothingMode.AntiAlias;
        layer.Transform = transform;
        layer.SetClip(_retained, CombineMode.Intersect);
    }

    private Bitmap? CommittedLayer(Rectangle bounds, Matrix transform, int count)
    {
        if (count == 0) return null;
        var key = (bounds, count, _editing);
        if (_overlay?.Size == _viewport.ClientSize && _overlayKey == key) return _overlay;

        var buffer = ZoomImageViewport.Surface(ref _overlay, _viewport.ClientSize);
        _overlayKey = null;
        using var layer = Graphics.FromImage(buffer);
        layer.Clear(Color.Transparent);
        PrepareLayer(layer, transform);
        AnnotationRenderer.RenderShapes(layer, _input.Image, _shapes.Take(count).Where(s => s != _editing), null);
        _overlayKey = key;
        return buffer;
    }

    private bool BeginEdit(MouseEventArgs e)
    {
        CommitText();
        _viewport.Focus();
        if (_cropPanel.Selection is { } crop) return BeginCrop(crop, e);
        if (!_viewport.ImageBounds.Contains(e.Location)) return false;
        _start = ToImage(e.Location);
        if (Bar.OcrMode)
        {
            _anchor = _end = CharacterAt(_start, false);
            _selecting = _anchor >= 0;
            Bar.ResultCopied = false;
            _viewport.Capture = _selecting;
            RefreshEditor();
            return _selecting;
        }
        if (Bar.Tool == ToolKind.None) return false;
        var handle = -1;
        if (_selected is not null)
        {
            var points = Handles(_selected, BoundsOf(_selected));
            using var transform = ViewTransform(_viewport.ImageBounds);
            transform.TransformPoints(points);
            handle = Array.FindIndex(points, point => Math.Abs(point.X - e.X) <= Px(6) && Math.Abs(point.Y - e.Y) <= Px(6));
        }
        var tolerance = (float)(Px(3) / _viewport.Zoom);
        if (handle < 0)
            _selected = _shapes.LastOrDefault(shape => AnnotationGeometry.Tool(shape) == Bar.Tool &&
                (!Bar.MarkingText || shape is MarkerShape { TextRuns: not null }) &&
                (shape is TextShape text ? BoundsOf(text).Contains(_start) : AnnotationGeometry.Hit(shape, _start, tolerance)));
        if (_selected is not null)
        {
            LoadStyle(_selected);
            if (_selected is TextShape text && e.Clicks > 1) { StartText(text); return true; }
            _drag = new Drag(_selected.Clone(), BoundsOf(_selected), handle, (ModifierKeys & Keys.Control) != 0);
            _draft = _selected.Clone();
            if (_drag.Duplicate && _draft is StepShape copy) Bar.Steps.Preview(copy);
        }
        else if (Bar.MarkingText)
        {
            _draft = Bar.TextMarker.Begin(_start, tolerance, Bar);
            if (_draft is null) { RefreshEditor(); return true; }
            _viewport.Cursor = Cursors.IBeam;
        }
        else if (Bar.Tool == ToolKind.Text)
        {
            StartText(null);
            return true;
        }
        else
        {
            _draft = Bar.StartShape(_start, 1);
            if (StrokeSampler.Supports(_draft)) _strokeSampler.Begin(_viewport.PointToScreen(e.Location));
        }
        _viewport.Capture = true;
        RefreshEditor();
        return true;
    }

    private void MoveEdit(Point client, bool finish = false)
    {
        if (_cropPanel.Selection is { } crop) { MoveCrop(crop, client); return; }
        if (_viewport.Panning) return;
        if (!_selecting && _draft is null)
        {
            if (Bar.MarkingText)
                _viewport.Cursor = _viewport.ImageBounds.Contains(client)
                    ? Bar.TextMarker.CursorAt(ToImage(client), (float)(Px(3) / _viewport.Zoom)) : Cursors.Default;
            return;
        }
        var point = ToImage(client);
        if (_selecting)
        {
            var end = CharacterAt(point, true);
            if (_end == end) return;
            _end = end;
            _viewport.Invalidate();
            return;
        }
        if (_draft is null) return;
        if (_drag is null && _draft is MarkerShape { TextRuns: not null } marker)
        {
            var bounds = Bar.TextMarker.Extend(marker, point);
            if (bounds.IsEmpty) return;
            using var markerView = ViewTransform(_viewport.ImageBounds);
            _viewport.Invalidate(ProjectDamage(bounds, markerView));
            return;
        }
        if (_drag is null && StrokeSampler.Supports(_draft))
        {
            var damage = _strokeSampler.Append(_draft, _viewport, client, ToImage, finish);
            if (damage.IsEmpty) return;
            using var strokeView = ViewTransform(_viewport.ImageBounds);
            var area = Rectangle.Intersect(ProjectDamage(damage, strokeView), _viewport.ClientRectangle);
            if (area.Width > 0 && area.Height > 0) _viewport.Invalidate(area);
            return;
        }
        var shift = (ModifierKeys & Keys.Shift) != 0;
        if (_lastMove == (point, shift)) return;
        _lastMove = (point, shift);
        using var transform = ViewTransform(_viewport.ImageBounds);
        var before = DraftArea(_draft, transform);
        if (_drag is { } drag)
        {
            var dx = point.X - _start.X;
            var dy = point.Y - _start.Y;
            if (drag.Handle >= 0 && _draft is ArrowShape arrow)
            {
                if (drag.Handle == 0) arrow.Start = point;
                else arrow.End = point;
            }
            else
            {
                var target = drag.Bounds;
                if (drag.Handle < 0) target.Location = AnnotationGeometry.Location(_retained, target, dx, dy);
                else target = AnnotationGeometry.Resize(_retained, target, drag.Handle, dx, dy, shift, _draft is TextShape or StepShape);
                AnnotationGeometry.Transform(_draft, drag.Original, drag.Bounds, target);
            }
        }
        else
        {
            if (shift && _draft is BoxShape) point = AnnotationGeometry.Square(_retained, _start, point);
            _draft.DragTo(point);
        }
        var dirty = Rectangle.Intersect(Rectangle.Union(before, DraftArea(_draft, transform)), _viewport.ClientRectangle);
        if (dirty.Width > 0 && dirty.Height > 0) _viewport.Invalidate(dirty);
    }

    private Rectangle DraftArea(Shape shape, Matrix transform)
    {
        // Text glyphs can extend beyond the measured layout box.
        if (shape is TextShape) return _viewport.ClientRectangle;
        var box = BoundsOf(shape);
        var margin = shape is ArrowShape ? Math.Max(16, shape.Width * 5) : shape.Width / 2;
        box.Inflate(margin, margin);
        return ProjectDamage(box, transform);
    }

    private static Rectangle ProjectDamage(RectangleF box, Matrix transform)
    {
        Span<PointF> corners = [box.Location, new PointF(box.Right, box.Bottom)];
        transform.TransformPoints(corners);
        // Round outwards and reserve two device pixels for anti-aliasing.
        return Rectangle.FromLTRB((int)Math.Floor(corners[0].X) - 2, (int)Math.Floor(corners[0].Y) - 2,
            (int)Math.Ceiling(corners[1].X) + 2, (int)Math.Ceiling(corners[1].Y) + 2);
    }

    private void EndEdit(Point client)
    {
        MoveEdit(client, finish: true);
        _cropScroll.Stop();
        _cropDrag = null;
        _selecting = false;
        if (_draft is null) return;
        if (!_draft.IsEmpty && (_drag is null || ToImage(client) != _start))
        {
            Record();
            if (_drag is { Duplicate: false }) _shapes[_shapes.IndexOf(_selected!)] = _draft;
            else Bar.Steps.Add(_shapes, _draft);
            _selected = _drag is null && _draft is (StepShape or MarkerShape { TextRuns: not null }) ? null : _draft;
            if (_selected is StepShape step) Bar.LoadStep(step, 1);
        }
        CancelGesture();
        RefreshEditor();
    }

    private void CancelGesture()
    {
        CancelCropDrag();
        _selecting = false;
        _lastMove = null;
        _draft = null;
        _drag = null;
        _viewport.Invalidate();
    }

    private void StartText(TextShape? existing)
    {
        _editing = existing;
        _start = existing?.At ?? _start;
        _textBox = new TextBox
        {
            Multiline = true, AcceptsReturn = true, WordWrap = false, Text = existing?.Text ?? "",
            BorderStyle = BorderStyle.FixedSingle, Tag = "annotation-text", ForeColor = Bar.Color,
            BackColor = AppTheme.ContrastingTone(Bar.Color)
        };
        Controls.Add(_textBox);
        _textBox.BringToFront();
        PositionText();
        _textBox.Focus();
        _textBox.SelectAll();
        _viewport.Invalidate();
    }

    private void PositionText()
    {
        if (_textBox is null) return;
        Point[] points = [_start];
        using var transform = ViewTransform(_viewport.ImageBounds);
        transform.TransformPoints(points);
        var size = (float)(Bar.FontSize * _viewport.Zoom * 96 / DeviceDpi * (_editing?.Scale.Height ?? 1));
        var previous = _editorFont;
        _editorFont = TextShape.CreateFont(Bar.FontFamily, Math.Max(8, size), TextShape.StyleOf(Bar.Bold, Bar.Italic));
        _textBox.Font = _editorFont;
        previous?.Dispose();
        var area = _viewport.Bounds;
        var width = Math.Min(Px(320), area.Width);
        var height = Math.Min(Math.Max(Px(72), _editorFont.Height * 2 + 8), area.Height);
        _textBox.Bounds = new Rectangle(Math.Clamp(points[0].X + area.X, area.Left, area.Right - width),
            Math.Clamp(points[0].Y + area.Y, area.Top, area.Bottom - height), width, height);
    }

    private void CommitText()
    {
        if (_textBox is null) return;
        var value = _textBox.Text;
        if (!string.IsNullOrWhiteSpace(value) && value != _editing?.Text)
        {
            Record();
            var text = _editing ?? new TextShape { At = _start, Color = Bar.Color, FontFamily = Bar.FontFamily,
                FontSize = Bar.FontSize, Bold = Bar.Bold, Italic = Bar.Italic };
            if (_editing is null) _shapes.Add(text);
            text.Text = value;
            _selected = text;
        }
        CloseText();
        RefreshEditor();
    }

    private void CloseText()
    {
        _textBox?.Dispose();
        _textBox = null;
        _editing = null;
        _editorFont?.Dispose();
        _editorFont = null;
        _viewport.Invalidate();
    }
}
