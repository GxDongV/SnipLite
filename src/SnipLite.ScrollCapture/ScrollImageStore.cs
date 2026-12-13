using System.Drawing.Imaging;

namespace SnipLite.ScrollCapture;

/// <summary>Stores appended strips on disk. Full-size history frames are not retained.</summary>
internal sealed class ScrollImageStore : IDisposable
{
    public const long MaxPixels = 32_000_000;
    public const int MaxHeight = 30_000;
    public const long MaxCacheBytes = 256 * 1024 * 1024;
    public const int MaxSegments = 512;
    private readonly string _directory;
    private readonly List<(string Path, int Height, int FrameHeight, long Bytes)> _strips = new();
    private FrameSample _lastSample = null!;
    private long _cacheBytes;
    public int Width { get; }
    public int Height { get; private set; }
    public int KeepTop { get; private set; }
    public int KeepBottom { get; private set; }
    internal bool FollowsLatest => KeepBottom == Height;
    public int ViewTop { get; private set; }
    public int FrameHeight => LastSample.Height;
    public int Tail => Height - FrameHeight;
    public int Count => _strips.Count;
    public Padding FixedEdges { get; private set; }
    public FrameSample LastSample => _lastSample;
    public string DirectoryPath => _directory;

    public ScrollImageStore(Bitmap first)
    {
        if (first.Width < 32 || first.Height < 80 || (long)first.Width * first.Height > 16_000_000 || first.Height > MaxHeight)
            throw new ArgumentOutOfRangeException(nameof(first));
        Width = first.Width;
        _directory = Path.Combine(Path.GetTempPath(), "SnipLite", "ScrollCapture", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        try { if (!Write(first, first.Height, new FrameSample(first))) throw new IOException("Capture cache budget exceeded."); }
        catch { Dispose(); throw; }
    }

    public bool CanAppend(int height)
    {
        var total = (long)Height + height;
        return height > 0 && Count < MaxSegments && total <= MaxHeight && Width * total <= MaxPixels;
    }

    internal Bitmap ReadFirstFrame() => new(_strips[0].Path);

    internal (int Height, string Path) PreviewStrip(int index)
    {
        var strip = _strips[index];
        return (strip.Height, strip.Path);
    }

    public bool Append(Bitmap current, FrameSample sample, int offset, Padding? confirmedEdges = null)
    {
        if (current.Width != Width || sample.Width != Width || current.Height != sample.Height ||
            sample.Height != _lastSample.Height || offset <= 0 || offset >= current.Height) return false;

        var edges = FixedEdges;
        if (Count == 1 && confirmedEdges is { } firstEdges) edges = firstEdges;
        var bodyHeight = current.Height - edges.Vertical;
        if (offset >= bodyHeight || !CanAppend(offset)) return false;
        // Cache the footer below each strip so Undo can restore the right footer.
        using var strip = current.Clone(new Rectangle(0, current.Height - edges.Bottom - offset,
            Width, offset + edges.Bottom), PixelFormat.Format32bppArgb);
        if (!Write(strip, offset, sample)) return false;
        FixedEdges = edges;
        return true;
    }

    private bool Write(Bitmap strip, int height, FrameSample sample)
    {
        var path = Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".png");
        try
        {
            strip.Save(path, ImageFormat.Png);
            var bytes = new FileInfo(path).Length + sample.Gray.Length;
            if (_cacheBytes + bytes > MaxCacheBytes) { File.Delete(path); return false; }
            File.WriteAllBytes(path + ".sample", sample.Gray);
            if (FollowsLatest) KeepBottom += height;
            _strips.Add((path, height, sample.Height, bytes)); Height += height; _cacheBytes += bytes; _lastSample = sample;
            ViewTop = Tail;
            return true;
        }
        catch { File.Delete(path); File.Delete(path + ".sample"); throw; }
    }

    public bool Undo()
    {
        if (_strips.Count <= 1) return false;
        var last = _strips[^1]; var previous = _strips[^2];
        var sample = new FrameSample(Width, previous.FrameHeight, File.ReadAllBytes(previous.Path + ".sample"));
        File.Delete(last.Path); File.Delete(last.Path + ".sample");
        _strips.RemoveAt(_strips.Count - 1); Height -= last.Height; _cacheBytes -= last.Bytes; _lastSample = sample;
        ViewTop = Tail;
        KeepBottom = Math.Min(Height, KeepBottom);
        if (KeepTop >= KeepBottom) KeepTop = 0;
        if (Count == 1) FixedEdges = Padding.Empty;
        return true;
    }

    internal void MoveView(int top) => ViewTop = Math.Clamp(top, 0, Tail);

    internal void Trim(bool fromTop, int row)
    {
        if (fromTop) KeepTop = Math.Clamp(row, 0, KeepBottom - 1);
        else KeepBottom = Math.Clamp(row, KeepTop + 1, Height);
    }

    public Bitmap Build(CancellationToken token = default) => ReadRows(KeepTop, KeepBottom, token);

    internal Bitmap ReadRows(int top, int bottom, CancellationToken token = default)
    {
        if (top < 0 || bottom > Height || top >= bottom) throw new ArgumentOutOfRangeException(nameof(top));
        var result = new Bitmap(Width, bottom - top, PixelFormat.Format32bppArgb);
        try
        {
            using var graphics = Graphics.FromImage(result);
            graphics.Clear(Color.White);
            graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            var y = -top;
            for (var index = 0; index < Count && y < result.Height; index++)
            {
                token.ThrowIfCancellationRequested();
                var strip = _strips[index];
                var first = index == 0;
                var height = first ? strip.Height - FixedEdges.Bottom : strip.Height;
                if (y + height <= 0 && index < Count - 1)
                {
                    y += height;
                    continue;
                }
                using var image = new Bitmap(strip.Path);
                var clip = first ? new Rectangle(0, y, Width, height) :
                    new Rectangle(FixedEdges.Left, y, Width - FixedEdges.Horizontal, height);
                graphics.SetClip(clip);
                graphics.DrawImageUnscaled(image, 0, y);
                y += height;
                if (index == Count - 1 && FixedEdges.Bottom > 0)
                {
                    graphics.SetClip(new Rectangle(0, y, Width, FixedEdges.Bottom));
                    graphics.DrawImageUnscaled(image, 0, y - height);
                }
            }
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    public void Dispose()
    {
        _strips.Clear();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }
}
