namespace SnipLite.ScrollCapture;

/// <summary>Draws a border outside the capture area.</summary>
internal sealed class CaptureOutline : ScrollCaptureOverlay
{
    private const int Rim = 3;
    private Bitmap? _review;
    private int _keptStart;
    private int _keptEnd;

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

    internal void ShowRows(Bitmap image, int start, int end)
    {
        _review?.Dispose();
        _review = image;
        _keptStart = Math.Clamp(start, 0, image.Height);
        _keptEnd = Math.Clamp(end, 0, image.Height);
        Region = null;
        Invalidate();
    }

    internal void ClearRows()
    {
        if (_review is null) return;
        RestoreRim();
        _review.Dispose();
        _review = null;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_review is null) return;
        e.Graphics.DrawImageUnscaled(_review, Rim, Rim);
        using var dim = new SolidBrush(Color.FromArgb(155, 20, 25, 32));
        e.Graphics.FillRectangle(dim, Rim, Rim, _review.Width, _keptStart);
        e.Graphics.FillRectangle(dim, Rim, Rim + _keptEnd, _review.Width, _review.Height - _keptEnd);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _review?.Dispose();
        base.Dispose(disposing);
    }
}
