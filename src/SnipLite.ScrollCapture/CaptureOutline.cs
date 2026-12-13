using System.Drawing.Drawing2D;

namespace SnipLite.ScrollCapture;

/// <summary>Draws a border outside the capture area.</summary>
internal sealed class CaptureOutline : ScrollCaptureOverlay
{
    private const int Rim = 3;
    private ScrollProgressPreview? _preview;
    private int _viewTop;
    private Bitmap? _review;
    private int _firstRow;
    private int _keptStart;
    private int _keptEnd;
    private int? _trimRow;

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var parameters = base.CreateParams; parameters.ExStyle |= 0x08000000 | 0x20 | 0x80; return parameters; }
    }
    public CaptureOutline(Rectangle selection, Color accent)
    {
        AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        Bounds = Rectangle.Inflate(selection, Rim, Rim); BackColor = accent;
        DoubleBuffered = true;
        RestoreRim();
    }

    private void RestoreRim()
    {
        var rim = new Region(ClientRectangle);
        rim.Exclude(Rectangle.Inflate(ClientRectangle, -Rim, -Rim));
        Region = rim;
    }

    private bool HasRows => _review is not null && _viewTop >= _firstRow &&
        _viewTop - _firstRow + ClientSize.Height - 2 * Rim <= _review.Height;

    internal bool ShowView(ScrollProgressPreview preview, ScrollImageStore store)
    {
        var top = store.ViewTop;
        var start = Math.Clamp(store.KeepTop - top, 0, store.FrameHeight);
        var end = Math.Clamp(store.KeepBottom - top, 0, store.FrameHeight);
        var marker = preview.TrimRow - top;
        if (_preview is null || _viewTop != top || _trimRow.HasValue != marker.HasValue)
        {
            if (_preview is null) Region = null;
            Invalidate();
        }
        else if (_trimRow is int oldRow && marker is int newRow && oldRow != newRow)
        {
            // With a stationary viewport only the changed mask and its edge need repainting.
            Invalidate(new Rectangle(Rim, Rim + Math.Min(oldRow, newRow) - 1, store.Width, Math.Abs(newRow - oldRow) + 2));
        }
        _preview = preview;
        _viewTop = top;
        _keptStart = start;
        _keptEnd = end;
        _trimRow = marker;
        return HasRows;
    }

    internal void CacheRows(Bitmap image, int firstRow)
    {
        _review?.Dispose();
        _review = image;
        _firstRow = firstRow;
        Invalidate();
    }

    internal void ClearRows()
    {
        if (_preview is null) return;
        _preview = null;
        RestoreRim();
        _review?.Dispose();
        _review = null;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_preview is null) return;
        var graphics = e.Graphics;
        var frame = Rectangle.Inflate(ClientRectangle, -Rim, -Rim);
        var visible = Rectangle.Intersect(frame, e.ClipRectangle);
        if (visible.Width <= 0 || visible.Height <= 0) return;
        if (HasRows)
        {
            var source = new Rectangle(visible.Left - Rim, _viewTop - _firstRow + visible.Top - Rim,
                visible.Width, visible.Height);
            graphics.DrawImage(_review!, visible, source, GraphicsUnit.Pixel);
        }
        else
        {
            graphics.FillRectangle(Brushes.White, frame);
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            _preview.DrawStrips(graphics, frame, _viewTop, frame.Height);
        }

        using var dim = new SolidBrush(Color.FromArgb(155, 20, 25, 32));
        graphics.FillRectangle(dim, Rim, Rim, frame.Width, _keptStart);
        graphics.FillRectangle(dim, Rim, Rim + _keptEnd, frame.Width, frame.Height - _keptEnd);
        if (_trimRow is not int row) return;
        // Keep the first and last retained rows visible at native resolution.
        var boundary = row == _keptStart ? row - 1 : row;
        if (boundary < 0 || boundary >= frame.Height) return;
        using var marker = new SolidBrush(BackColor);
        graphics.FillRectangle(marker, Rim, Rim + boundary, frame.Width, 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _review?.Dispose();
        base.Dispose(disposing);
    }
}
