using System.Drawing.Drawing2D;

namespace SnipLite;

internal sealed partial class CaptureForm
{
    private sealed record AnnotationDrag(Shape Shape, Shape Original, RectangleF Bounds, Point Start,
        int Handle, bool Duplicate, EditState? Before = null);

    private static Shape? _copiedAnnotation;
    private Shape? _selectedAnnotation;
    private AnnotationDrag? _annotationDrag;
    private Shape? _draggedCopy;

    private Shape? SelectedAnnotation => _bar.Tool == ToolKind.Text ? _activeText : _selectedAnnotation;
    private bool CanConstrainAnnotationResize => _annotationDrag is { Handle: >= 0, Shape: BoxShape or TextShape };

    private Shape? HitAnnotation(Point point)
    {
        if (!_selection.Contains(point) || _bar.Tool is ToolKind.None or ToolKind.Text) return null;
        for (var i = _shapes.Count - 1; i >= 0; i--)
        {
            var shape = _shapes[i];
            if (_bar.MarkingText && shape is not MarkerShape { TextRuns: not null }) continue;
            if (AnnotationGeometry.Tool(shape) == _bar.Tool && AnnotationGeometry.Hit(shape, point, 4 * Ui))
                return shape;
        }
        return null;
    }

    private Point[] AnnotationHandles(Shape? shape, RectangleF bounds) => shape is ArrowShape arrow
        ? [arrow.Start, arrow.End]
        : Anchors(Rectangle.Round(shape is null or TextShape ? AnnotationFrame(bounds, text: true) : bounds)).ToArray();

    private Rectangle AnnotationHandleBounds(Point point)
    {
        var size = Math.Max(6, (int)Math.Round(8 * Ui));
        return new Rectangle(point.X - size / 2, point.Y - size / 2, size, size);
    }

    private int HitAnnotationHandle(Shape? shape, RectangleF bounds, Point point)
    {
        if (bounds.IsEmpty) return -1;
        var tolerance = Math.Max(1, (int)Math.Round(2 * Ui));
        return AnnotationGeometry.NearestHandle(AnnotationHandles(shape, bounds), point, AnnotationHandleBounds, tolerance);
    }

    private void DrawAnnotationSelection(Graphics graphics)
    {
        if (!_hasSelection || _ocrMode || _recognitionBusy) return;
        var shape = SelectedAnnotation;
        var bounds = _ime is not null ? TextInputBounds(graphics)
            : shape is not null ? AnnotationGeometry.Bounds(shape, graphics) : RectangleF.Empty;
        if (bounds.IsEmpty) return;
        var frame = AnnotationFrame(bounds, text: shape is null or TextShape);
        using var border = new Pen(_settings.Accent, Math.Max(1, Ui)) { DashStyle = DashStyle.Dash };
        graphics.DrawRectangle(border, frame.X, frame.Y, frame.Width, frame.Height);
        border.DashStyle = DashStyle.Solid;
        using var fill = new SolidBrush(AppTheme.Current.Card);
        foreach (var point in AnnotationHandles(shape, bounds))
        {
            var handle = AnnotationHandleBounds(point);
            graphics.FillRectangle(fill, handle);
            graphics.DrawRectangle(border, handle);
        }
    }

    private RectangleF AnnotationFrame(RectangleF bounds, bool text = false)
    {
        // Text handles leave room for the caret, even after shrinking a short word.
        var inset = (text ? 8 : 3) * Ui;
        return RectangleF.Inflate(bounds, inset, inset);
    }

    private bool BeginTextAnnotationDrag(Point point)
    {
        using var graphics = CreateGraphics();
        var bounds = _ime is not null ? TextInputBounds(graphics)
            : _activeText?.Bounds(graphics) ?? RectangleF.Empty;
        var handle = HitAnnotationHandle(_activeText, bounds, point);
        if (handle < 0 && (bounds.IsEmpty || !_selection.Contains(point)
            || bounds.Contains(point) || !AnnotationFrame(bounds, text: true).Contains(point))) return false;

        CommitText();
        if (_activeText is not { } text) return false;
        StartAnnotationDrag(text, point, handle, false);
        return true;
    }

    private bool BeginAnnotationDrag(Point point, bool clone)
    {
        if (_bar.Tool == ToolKind.Text)
        {
            if (!clone || HitText(point) is not { } text) return false;
            SelectAnnotation(text);
            StartAnnotationDrag(text, point, -1, true);
            return true;
        }

        if (_selectedAnnotation is { } selected)
        {
            using var graphics = CreateGraphics();
            var handle = HitAnnotationHandle(selected, AnnotationGeometry.Bounds(selected, graphics), point);
            if (!clone && handle >= 0)
            {
                StartAnnotationDrag(selected, point, handle, false);
                return true;
            }
        }

        var hit = HitAnnotation(point);
        if (hit is null && _selectedAnnotation is { } current && !_bar.MarkingText && _selection.Contains(point))
        {
            using var graphics = CreateGraphics();
            if (AnnotationFrame(AnnotationGeometry.Bounds(current, graphics)).Contains(point))
                hit = current;
        }
        if (hit is null && !_selection.Contains(point)) return false;
        if (hit is not null || _selectedAnnotation is not null || _activeText is not null)
            SelectAnnotation(hit);
        if (hit is null) return false;
        StartAnnotationDrag(hit, point, -1, clone);
        return true;
    }

    private void StartAnnotationDrag(Shape shape, Point point, int handle, bool clone)
    {
        using var graphics = CreateGraphics();
        _annotationDrag = new AnnotationDrag(shape, shape.Clone(), AnnotationGeometry.Bounds(shape, graphics),
            point, handle, clone);
        Capture = true;
        UpdateCursor();
        Invalidate();
    }

    private void DragAnnotation(Point point, bool constrain)
    {
        var drag = _annotationDrag!;
        var dx = point.X - drag.Start.X;
        var dy = point.Y - drag.Start.Y;
        if (drag.Before is null)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) < Math.Max(2, 2 * Ui)) return;
            _annotationDrag = drag = drag with { Before = Snapshot() };
        }
        var shape = drag.Shape;
        if (drag.Duplicate)
        {
            if (_draggedCopy is null)
            {
                _draggedCopy = drag.Original.Clone();
                _bar.Steps.Add(_shapes, _draggedCopy);
                SelectAnnotation(_draggedCopy);
            }
            shape = _draggedCopy;
        }
        var bounds = drag.Bounds;
        if (drag.Handle < 0)
        {
            var location = AnnotationLocation(bounds, dx, dy);
            bounds.Location = location;
            AnnotationGeometry.Transform(shape, drag.Original, drag.Bounds, bounds);
        }
        else if (shape is ArrowShape arrow)
        {
            var original = (ArrowShape)drag.Original;
            var endpoint = drag.Handle == 0 ? original.Start : original.End;
            endpoint = new Point(Math.Clamp(endpoint.X + dx, _selection.Left, _selection.Right),
                Math.Clamp(endpoint.Y + dy, _selection.Top, _selection.Bottom));
            var other = drag.Handle == 0 ? original.End : original.Start;
            if (Math.Max(Math.Abs(endpoint.X - other.X), Math.Abs(endpoint.Y - other.Y)) >= 3)
            {
                if (drag.Handle == 0) arrow.Start = endpoint;
                else arrow.End = endpoint;
            }
        }
        else
        {
            var resized = ResizeAnnotation(bounds, drag.Handle, dx, dy, constrain && CanConstrainAnnotationResize,
                preserveRatio: shape is TextShape or StepShape);
            AnnotationGeometry.Transform(shape, drag.Original, bounds, resized);
        }
        InvalidateAnnotations();
    }

    private RectangleF ResizeAnnotation(RectangleF bounds, int handle, int dx, int dy, bool constrain, bool preserveRatio) =>
        AnnotationGeometry.Resize(_selection, bounds, handle, dx, dy, constrain, preserveRatio);

    private PointF AnnotationLocation(RectangleF bounds, int dx, int dy) => AnnotationGeometry.Location(_selection, bounds, dx, dy);

    private void FinishAnnotationDrag(bool cancel)
    {
        if (_annotationDrag is not { } drag) return;
        _annotationDrag = null;
        _draggedCopy = null;
        if (drag.Before is { } before && cancel)
        {
            var index = _shapes.IndexOf(drag.Shape);
            RestoreEdit(before);
            if (index >= 0) SelectAnnotation(_shapes[index]);
        }
        else if (drag.Before is { } undo)
        {
            ClearQrResult();
            _undo.Push(undo);
            _redo.Clear();
            SelectAnnotation(SelectedAnnotation);
        }
        Capture = false;
        UpdateCursor();
        InvalidateAnnotations();
    }

    private void SelectAnnotation(Shape? shape)
    {
        _selectedAnnotation = shape is TextShape ? null : shape;
        _activeText = shape as TextShape;
        if (shape is TextShape text) LoadTextStyle(text);
        else if (shape is not null)
        {
            _bar.Color = shape.Color;
            _bar.Fill = shape.Fill;
            if (shape is StepShape step) _bar.LoadStep(step, Ui);
            else if (shape is MarkerShape marker)
            {
                if (marker.TextRuns is null) _bar.MarkerWidth = shape.Width / Ui;
                _bar.MarkerOpacity = marker.Opacity;
                _bar.MarkerMode = marker.Mode;
                RefreshTextMarker();
            }
            else if (shape is StrokeAreaShape area)
            {
                _bar.BrushWidth = shape.Width / Ui;
                if (area is MosaicShape mosaic)
                {
                    _bar.MosaicBlock = mosaic.Block;
                    _bar.MosaicRectangle = area.Rectangular;
                }
                else _bar.EraserRectangle = area.Rectangular;
            }
            else
            {
                _bar.StrokeWidth = shape.Width / Ui;
                if (shape is ArrowShape arrow) _bar.ArrowStyle = arrow.Style;
            }
        }
        Invalidate();
    }

    private bool HandleAnnotationShortcut(Keys keys)
    {
        if (!_hasSelection || _recognitionBusy || _ocrMode || _ime is not null || _sizeEditorOpen) return false;
        if (_annotationDrag is not null)
        {
            if ((keys & Keys.KeyCode) == Keys.ShiftKey && CanConstrainAnnotationResize) return false;
            if ((keys & ~Keys.Shift) == Keys.Escape) FinishAnnotationDrag(cancel: true);
            return true;
        }
        if (_dragMode != 0 || _slider is not null) return false;
        var selected = SelectedAnnotation;
        if (keys == (Keys.Control | Keys.Shift | Keys.C) && selected is not null)
        {
            _copiedAnnotation = selected.Clone();
            return true;
        }
        if (keys == (Keys.Control | Keys.Shift | Keys.V) && _copiedAnnotation is { } copied)
        {
            using var graphics = CreateGraphics();
            var bounds = AnnotationGeometry.Bounds(copied, graphics);
            var offset = (int)Math.Round(12 * Ui);
            var source = SelectedAnnotation ?? copied;
            var reference = AnnotationGeometry.Bounds(source, graphics);
            var target = new RectangleF(
                Math.Clamp(reference.X + offset, _selection.Left, Math.Max(_selection.Left, _selection.Right - bounds.Width)),
                Math.Clamp(reference.Y + offset, _selection.Top, Math.Max(_selection.Top, _selection.Bottom - bounds.Height)),
                bounds.Width, bounds.Height);
            var shape = copied.Clone();
            AnnotationGeometry.Transform(shape, copied, bounds, target);
            SaveUndo();
            _bar.Steps.Add(_shapes, shape);
            ActivateTool(AnnotationGeometry.Tool(shape));
            SelectAnnotation(shape);
            InvalidateAnnotations();
            return true;
        }
        if (keys == Keys.Delete && selected is not null)
        {
            SaveUndo();
            _bar.Steps.Remove(_shapes, selected);
            SelectAnnotation(null);
            InvalidateAnnotations();
            return true;
        }
        return false;
    }

    private bool SetAnnotationCursor(Point point)
    {
        var shape = SelectedAnnotation;
        if (shape is not null || _ime is not null)
        {
            using var graphics = CreateGraphics();
            var bounds = _ime is not null ? TextInputBounds(graphics) : AnnotationGeometry.Bounds(shape!, graphics);
            var handle = HitAnnotationHandle(shape, bounds, point);
            if (handle >= 0)
            {
                Cursor = shape is ArrowShape ? Cursors.Cross : AnnotationGeometry.ResizeCursor(handle);
                return true;
            }
            if (!_bar.MarkingText && !bounds.IsEmpty && _selection.Contains(point) && AnnotationFrame(bounds, text: _bar.Tool == ToolKind.Text).Contains(point)
                && (_bar.Tool != ToolKind.Text || !bounds.Contains(point)))
            {
                Cursor = Cursors.SizeAll;
                return true;
            }
        }
        if (HitAnnotation(point) is null) return false;
        Cursor = Cursors.SizeAll;
        return true;
    }

    private void ChangeAnnotationStyle<T>(Func<T, bool> needsChange, Action<T> change) where T : Shape
    {
        if (_selectedAnnotation is not T shape || !needsChange(shape)) return;
        SaveUndo();
        change(shape);
        InvalidateAnnotations();
    }

    private void CommitAnnotationSlider(string slider)
    {
        if (slider == "opacity")
            ChangeAnnotationStyle<MarkerShape>(shape => shape.Opacity != _bar.MarkerOpacity, shape => shape.Opacity = _bar.MarkerOpacity);
        else if (slider == "strength")
            ChangeAnnotationStyle<MosaicShape>(shape => shape.Block != _bar.MosaicBlock, shape => shape.Block = _bar.MosaicBlock);
    }
}
