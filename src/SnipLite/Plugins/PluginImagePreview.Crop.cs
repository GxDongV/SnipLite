using System.Drawing.Drawing2D;

namespace SnipLite.Plugins;

internal sealed partial class PluginImagePreview
{
    private readonly CropToolbar _cropPanel = new();
    private const int MoveBox = -1, NewBox = -2;
    private sealed record CropDrag(Rectangle Original, Point Start, int Handle);
    private CropDrag? _cropDrag;
    private readonly System.Windows.Forms.Timer _cropScroll = new() { Interval = 24 };
    private Point _dragClient;

    private void ScrollCrop()
    {
        if (_cropDrag is null || !_viewport.Capture || _cropPanel.Selection is not { } crop)
        {
            _cropScroll.Stop();
            return;
        }
        var size = _viewport.ClientSize;
        var edge = Px(12);
        int Step(int p, int limit) => Math.Clamp(p < edge ? p - edge : Math.Max(0, p - limit + edge), -Px(24), Px(24));
        var before = _viewport.AutoScrollPosition;
        _viewport.AutoScrollPosition = new Point(Math.Max(0, -before.X + Step(_dragClient.X, size.Width)),
            Math.Max(0, -before.Y + Step(_dragClient.Y, size.Height)));
        if (_viewport.AutoScrollPosition == before) _cropScroll.Stop();
        else MoveCrop(crop, _dragClient);
    }

    private (ImageFitMode Mode, double Zoom, Point Scroll) _beforeCrop;

    private void ToggleCrop()
    {
        if (_cropPanel.Selection is null)
        {
            CloseTranslation();
            SetTool(ToolKind.None);
            _beforeCrop = (_viewport.FitMode, _viewport.Zoom, _viewport.AutoScrollPosition);
            _cropPanel.Begin(_retained);
            _viewport.Fit(ImageFitMode.Image);
        }
        else EndCrop();
        RefreshEditor();
    }

    private void FrameCrop()
    {
        if (_cropPanel.Selection is not { } crop) return;
        var rect = crop.Bounds;
        rect.Offset(-crop.Image.Left, -crop.Image.Top);
        _viewport.FrameRegion(rect);
    }

    private void EndCrop(bool applied = false)
    {
        if (_cropPanel.Selection is null) return;
        _cropScroll.Stop();
        _cropDrag = null;
        _cropPanel.End();
        _viewport.Cursor = Cursors.Default;
        _viewport.Focus();
        if (applied) _viewport.Fit(_beforeCrop.Mode == ImageFitMode.Image ? ImageFitMode.Image : ImageFitMode.Width);
        else
        {
            if (_beforeCrop.Mode == ImageFitMode.Manual) _viewport.SetZoom(_beforeCrop.Zoom);
            else _viewport.Fit(_beforeCrop.Mode);
            _viewport.AutoScrollPosition = new Point(-_beforeCrop.Scroll.X, -_beforeCrop.Scroll.Y);
        }
    }

    private void Crop()
    {
        if (_cropPanel.CanApply) ApplyEdit(_cropPanel.Selection!.Bounds, _shapes);
    }

    private Point CropPoint(Point client)
    {
        var point = _viewport.ImagePoint(client);
        return new Point(_retained.X + Math.Clamp((int)Math.Round(point.X), 0, _retained.Width),
            _retained.Y + Math.Clamp((int)Math.Round(point.Y), 0, _retained.Height));
    }

    private int CropHandle(CropSelection crop, Point client)
    {
        var box = crop.Project(_viewport.ImageBounds);
        var handle = AnnotationGeometry.NearestHandle(AnnotationGeometry.Anchors(box), client,
            p => new Rectangle(p.X - Px(4), p.Y - Px(4), Px(8), Px(8)), Px(4));
        if (handle >= 0) return handle;
        var edge = Px(4);
        if (Rectangle.Inflate(box, edge, edge).Contains(client))
        {
            if (Math.Abs(client.X - box.Left) <= edge) return 3;
            if (Math.Abs(client.X - box.Right) <= edge) return 4;
            if (Math.Abs(client.Y - box.Top) <= edge) return 1;
            if (Math.Abs(client.Y - box.Bottom) <= edge) return 6;
        }
        return crop.Changed && box.Contains(client) ? MoveBox : NewBox;
    }

    private bool BeginCrop(CropSelection crop, MouseEventArgs e)
    {
        var handle = CropHandle(crop, e.Location);
        if (handle == NewBox && !_viewport.ImageBounds.Contains(e.Location)) return false;
        if (e.Clicks > 1 && handle == MoveBox) { RunAction(Crop); return true; }
        _cropDrag = new CropDrag(crop.Bounds, CropPoint(e.Location), handle);
        _viewport.Capture = true;
        return true;
    }

    private void MoveCrop(CropSelection crop, Point client)
    {
        if (_viewport.Panning) return;
        if (_cropDrag is not { } drag)
        {
            _viewport.Cursor = CropHandle(crop, client) switch
            {
                MoveBox => Cursors.SizeAll,
                NewBox => Cursors.Cross,
                var handle => AnnotationGeometry.ResizeCursor(handle)
            };
            return;
        }
        _dragClient = client;
        var edge = Px(12);
        _cropScroll.Enabled = !Rectangle.Inflate(_viewport.ClientRectangle, -edge, -edge).Contains(client);
        var point = CropPoint(client);
        var dx = point.X - drag.Start.X;
        var dy = point.Y - drag.Start.Y;
        var shift = (ModifierKeys & Keys.Shift) != 0;
        if (drag.Handle == MoveBox) crop.Move(drag.Original, dx, dy);
        else if (drag.Handle == NewBox)
        {
            if (point == drag.Start) crop.Move(drag.Original, 0, 0);
            else crop.DrawFrom(drag.Start, point, shift);
        }
        else crop.Resize(drag.Original, drag.Handle, dx, dy, shift);
        _cropPanel.UpdateSelection();
    }

    private void CancelCropDrag()
    {
        if (_cropDrag is not { } drag || _cropPanel.Selection is not { } crop) return;
        _cropScroll.Stop();
        _cropDrag = null;
        crop.Move(drag.Original, 0, 0);
        _cropPanel.UpdateSelection();
    }

    private bool HandleCropKey(Keys key)
    {
        if (_cropPanel.Selection is not { } crop) return false;
        if (key == Keys.Escape)
        {
            if (_cropDrag is null) ToggleCrop();
            else { CancelCropDrag(); _viewport.Capture = false; }
            return true;
        }
        if (_cropDrag is not null) return true;
        if (key == Keys.Enter && (_cropPanel.EditingNumber || !_cropPanel.ContainsFocus))
        {
            RunAction(Crop);
            return true;
        }
        if (_cropPanel.EditingNumber || (key & Keys.Modifiers) is not (Keys.None or Keys.Shift)) return false;
        var step = (key & Keys.Shift) == 0 ? 1 : 10;
        var delta = (key & Keys.KeyCode) switch
        {
            Keys.Left => new Point(-step, 0), Keys.Right => new Point(step, 0),
            Keys.Up => new Point(0, -step), Keys.Down => new Point(0, step), _ => Point.Empty
        };
        if (delta.IsEmpty) return false;
        crop.Move(crop.Bounds, delta.X, delta.Y);
        _cropPanel.UpdateSelection();
        return true;
    }

    private void DrawCrop(Graphics g, Rectangle image)
    {
        if (_cropPanel.Selection is not { } crop) return;
        var box = crop.Project(image);
        var state = g.Save();
        g.PixelOffsetMode = PixelOffsetMode.Default;
        using (var shade = new SolidBrush(Color.FromArgb(145, Color.Black)))
        {
            g.ExcludeClip(box);
            g.FillRectangle(shade, image);
        }
        g.Restore(state);
        using var shadow = new Pen(Color.FromArgb(160, Color.Black), 3);
        using var white = new Pen(Color.White);
        g.DrawRectangle(shadow, box);
        g.DrawRectangle(white, box);
        if (box.Width > Px(48) && box.Height > Px(48))
        {
            using var grid = new Pen(Color.FromArgb(170, Color.White));
            using var contrast = new Pen(Color.FromArgb(85, Color.Black));
            for (var i = 1; i <= 2; i++)
            {
                var x = box.X + box.Width * i / 3;
                var y = box.Y + box.Height * i / 3;
                g.DrawLine(contrast, x + 1, box.Top, x + 1, box.Bottom);
                g.DrawLine(contrast, box.Left, y + 1, box.Right, y + 1);
                g.DrawLine(grid, x, box.Top, x, box.Bottom);
                g.DrawLine(grid, box.Left, y, box.Right, y);
            }
        }
        var arm = Math.Max(1, Math.Min(Px(13), Math.Min(box.Width, box.Height) / 4));
        using var grip = new Pen(Color.White, Px(3)) { StartCap = LineCap.Square, EndCap = LineCap.Square };
        shadow.Width = grip.Width + 2;
        foreach (var p in AnnotationGeometry.Anchors(box))
        {
            var x = p.X == box.Left ? 1 : p.X == box.Right ? -1 : 0;
            var y = p.Y == box.Top ? 1 : p.Y == box.Bottom ? -1 : 0;
            if (x * y == 0 && Math.Min(box.Width, box.Height) < Px(36)) continue;
            Point[] points = x == 0 ? [new(p.X - arm / 2, p.Y), new(p.X + arm / 2, p.Y)]
                : y == 0 ? [new(p.X, p.Y - arm / 2), new(p.X, p.Y + arm / 2)]
                : [new(p.X + x * arm, p.Y), p, new(p.X, p.Y + y * arm)];
            g.DrawLines(shadow, points);
            g.DrawLines(grip, points);
        }
    }
}
