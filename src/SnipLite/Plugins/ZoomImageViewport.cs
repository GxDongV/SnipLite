using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace SnipLite.Plugins;

internal enum ImageFitMode { Width, Image, Manual }

/// <summary>Draws only the visible source pixels. Zooming never allocates a scaled long bitmap.</summary>
internal sealed class ZoomImageViewport : ScrollableControl
{
    internal const double MinZoom = .01;
    internal const double MaxZoom = 8;
    private Bitmap? _image;
    private Bitmap? _background;
    private Rectangle _cachedBounds;
    private Color _cachedSidebar;
    private readonly ImageAttributes _previewSampling = CreatePreviewSampling();

    private static ImageAttributes CreatePreviewSampling()
    {
        var sampling = new ImageAttributes();
        sampling.SetWrapMode(WrapMode.TileFlipXY);
        // GDI+ treats #0D0B0C as untouched when transferring a DC back to a bitmap.
        // Escape only this opaque display value by one blue level. Source and output stay exact.
        sampling.SetRemapTable([new ColorMap
        {
            OldColor = Color.FromArgb(13, 11, 12),
            NewColor = Color.FromArgb(13, 11, 13)
        }], ColorAdjustType.Bitmap);
        return sampling;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _previewSampling.Dispose();
            _background?.Dispose();
        }
        base.Dispose(disposing);
    }

    private double _zoom = 1;
    private ImageFitMode _fitMode = ImageFitMode.Width;
    private bool _layingOut;
    private Point? _grab;
    private Point _grabScroll;
    internal event Action? ViewChanged;
    internal event Action<Graphics, Rectangle, Rectangle>? DrawOverlay;
    internal Func<MouseEventArgs, bool>? BeginEdit;
    internal bool SpaceHeld;
    internal bool Panning => _grab.HasValue;
    internal double Zoom => _zoom;
    internal ImageFitMode FitMode => _fitMode;
    private int Gap => (int)Math.Round(12 * DeviceDpi / 96f);
    internal Rectangle ImageBounds
    {
        get
        {
            var size = ScaledSize;
            return new Rectangle(Math.Max(Gap, (ClientSize.Width - size.Width) / 2) + AutoScrollPosition.X,
                Math.Max(Gap, (ClientSize.Height - size.Height) / 2) + AutoScrollPosition.Y, size.Width, size.Height);
        }
    }
    private Size ScaledSize => _image is null ? Size.Empty : new Size(Math.Max(1, (int)Math.Round(_image.Width * _zoom)), Math.Max(1, (int)Math.Round(_image.Height * _zoom)));

    public ZoomImageViewport()
    {
        AutoScroll = true; TabStop = true; DoubleBuffered = true; ResizeRedraw = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    internal void SetImage(Bitmap image)
    {
        _image = image; _cachedBounds = Rectangle.Empty; AutoScrollPosition = Point.Empty; Reflow();
    }
    internal void ClearImage()
    {
        _image = null;
        _background?.Dispose();
        _background = null;
        AutoScrollMinSize = Size.Empty;
        Invalidate();
    }
    internal PointF ImagePoint(Point viewportPoint)
    {
        var bounds = ImageBounds;
        if (_image is null) return PointF.Empty;
        return new PointF((viewportPoint.X - bounds.X) * (_image.Width / (float)bounds.Width),
            (viewportPoint.Y - bounds.Y) * (_image.Height / (float)bounds.Height));
    }
    internal void Fit(ImageFitMode mode)
    {
        if (mode == ImageFitMode.Manual) { SetZoom(1); return; }
        _fitMode = mode; AutoScrollPosition = Point.Empty; Reflow();
    }
    internal void SetZoom(double zoom, Point? anchor = null)
    {
        if (_image is null || !double.IsFinite(zoom)) return;
        var pivot = anchor ?? new Point(ClientSize.Width / 2, ClientSize.Height / 2);
        var imagePoint = ImagePoint(pivot);
        _fitMode = ImageFitMode.Manual; _zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        Reflow();
        var size = ScaledSize;
        var left = Math.Max(Gap, (ClientSize.Width - size.Width) / 2);
        var top = Math.Max(Gap, (ClientSize.Height - size.Height) / 2);
        AutoScrollPosition = new Point(Math.Max(0, (int)Math.Round(imagePoint.X * _zoom + left - pivot.X)),
            Math.Max(0, (int)Math.Round(imagePoint.Y * _zoom + top - pivot.Y)));
        ViewChanged?.Invoke();
        Invalidate();
    }

    // Fit the crop with room for its handles, retaining context on normal-sized images.
    internal void FrameRegion(Rectangle region)
    {
        if (_image is null || region.IsEmpty) return;
        if (region.Size == _image.Size) { Fit(ImageFitMode.Image); return; }
        var margin = 2 * Gap;
        var width = Width - SystemInformation.VerticalScrollBarWidth - margin;
        var height = Height - SystemInformation.HorizontalScrollBarHeight - margin;
        var scale = Math.Min(width / (double)region.Width, height / (double)region.Height);
        _fitMode = ImageFitMode.Manual;
        _zoom = Math.Clamp(scale, MinZoom, 1);
        Reflow();
        var size = ScaledSize;
        var cx = (region.X + region.Width / 2d) * size.Width / _image.Width;
        var cy = (region.Y + region.Height / 2d) * size.Height / _image.Height;
        AutoScrollPosition = new Point(Math.Max(0, (int)Math.Round(cx + Gap - ClientSize.Width / 2d)),
            Math.Max(0, (int)Math.Round(cy + Gap - ClientSize.Height / 2d)));
        Invalidate();
    }

    private void Reflow()
    {
        if (_layingOut || _image is null || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        _layingOut = true;
        try
        {
            // Work from the viewport without bars, then reserve a vertical bar for width-fit long images.
            var width = ClientSize.Width + (VScroll ? SystemInformation.VerticalScrollBarWidth : 0);
            var height = ClientSize.Height + (HScroll ? SystemInformation.HorizontalScrollBarHeight : 0);
            if (_fitMode == ImageFitMode.Width)
            {
                var available = width - 2 * Gap;
                var candidate = Math.Min(1, available / (double)_image.Width);
                if (_image.Height * candidate + 2 * Gap > height) available -= SystemInformation.VerticalScrollBarWidth;
                _zoom = Math.Clamp(Math.Min(1, available / (double)_image.Width), MinZoom, MaxZoom);
            }
            else if (_fitMode == ImageFitMode.Image)
                _zoom = Math.Clamp(Math.Min(1, Math.Min((width - 2 * Gap) / (double)_image.Width, (height - 2 * Gap) / (double)_image.Height)), MinZoom, MaxZoom);
            var scaled = ScaledSize;
            AutoScrollMinSize = new Size(scaled.Width + 2 * Gap, scaled.Height + 2 * Gap);
            Invalidate();
            ViewChanged?.Invoke();
        }
        finally { _layingOut = false; }
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Reflow(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Reflow(); }
    protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if ((ModifierKeys & Keys.Control) != 0)
        {
            SetZoom(_zoom * Math.Pow(1.2, e.Delta / 120d), e.Location);
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            return;
        }
        base.OnMouseWheel(e); ViewChanged?.Invoke(); Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button is not (MouseButtons.Left or MouseButtons.Middle) || _image is null) return;
        if (e.Button == MouseButtons.Left && !SpaceHeld && BeginEdit?.Invoke(e) == true) return;
        Focus(); _grab = e.Location; _grabScroll = AutoScrollPosition; Capture = true; Cursor = Cursors.SizeAll;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_grab is not Point start) return;
        AutoScrollPosition = new Point(Math.Max(0, -_grabScroll.X + start.X - e.X), Math.Max(0, -_grabScroll.Y + start.Y - e.Y));
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button is MouseButtons.Left or MouseButtons.Middle) { _grab = null; Capture = false; Cursor = Cursors.Default; }
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) { _grab = null; Cursor = Cursors.Default; }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var sidebar = AppTheme.Current.Sidebar;
        if (_image is null) { e.Graphics.Clear(sidebar); return; }
        var clip = Rectangle.Intersect(ClientRectangle, e.ClipRectangle);
        if (clip.Width <= 0 || clip.Height <= 0) return;
        var bounds = ImageBounds;
        var interpolation = _zoom < 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;

        // Only resample when the view changes. The cached surface never spans the full long image.
        var resized = _background?.Size != ClientSize;
        var background = Surface(ref _background, ClientSize);
        if (resized || _cachedBounds != bounds || _cachedSidebar != sidebar)
        {
            _cachedBounds = Rectangle.Empty;
            using var canvas = Graphics.FromImage(background);
            canvas.Clear(sidebar);
            var visible = Rectangle.Intersect(bounds, ClientRectangle);
            if (Image.IsAlphaPixelFormat(_image.PixelFormat)) canvas.FillRectangle(Brushes.White, visible);
            canvas.InterpolationMode = interpolation;
            canvas.PixelOffsetMode = PixelOffsetMode.Half;
            DrawVisible(canvas, _image, bounds, visible, _previewSampling);
            _cachedBounds = bounds;
            _cachedSidebar = sidebar;
        }
        e.Graphics.DrawImage(background, clip, clip, GraphicsUnit.Pixel);
        e.Graphics.InterpolationMode = interpolation;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        DrawOverlay?.Invoke(e.Graphics, bounds, clip);
    }

    internal static Bitmap Surface(ref Bitmap? buffer, Size size)
    {
        if (buffer?.Size == size) return buffer;
        buffer?.Dispose();
        buffer = null;
        return buffer = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
    }

    internal static void DrawVisible(Graphics graphics, Bitmap image, Rectangle bounds, Rectangle clip, ImageAttributes? sampling = null)
    {
        var visible = Rectangle.Intersect(bounds, clip);
        if (visible.Width <= 0 || visible.Height <= 0) return;
        if (bounds.Size == image.Size)
        {
            var source = new Rectangle(visible.X - bounds.X, visible.Y - bounds.Y, visible.Width, visible.Height);
            graphics.DrawImage(image, visible, source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel, sampling);
            return;
        }
        // Bicubic samples outside the image would otherwise blend the white backdrop into dark edges.
        using var edges = sampling is null ? new ImageAttributes() : null;
        edges?.SetWrapMode(WrapMode.TileFlipXY);
        // Use the rounded destination size for the source mapping to avoid seams at fractional zoom.
        var sx = image.Width / (double)bounds.Width;
        var sy = image.Height / (double)bounds.Height;
        graphics.DrawImage(image, visible, (float)((visible.X - bounds.X) * sx), (float)((visible.Y - bounds.Y) * sy),
            (float)(visible.Width * sx), (float)(visible.Height * sy), GraphicsUnit.Pixel, sampling ?? edges);
    }
}
