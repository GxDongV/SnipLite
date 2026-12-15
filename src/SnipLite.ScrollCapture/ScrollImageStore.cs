using System.Drawing.Imaging;

namespace SnipLite.ScrollCapture;

/// <summary>Stores strips in page order on disk. Full-size history frames are not retained.</summary>
internal sealed class ScrollImageStore : IDisposable
{
    public const long MaxPixels = 32_000_000;
    public const int MaxHeight = 30_000;
    public const long MaxCacheBytes = 256 * 1024 * 1024;
    public const int MaxSegments = 512;
    private readonly string _directory;
    internal enum Side { Initial, Top, Bottom }
    internal sealed record Strip(string Path, int Height, int StoredHeight, long Bytes, Side Side);
    private readonly List<Strip> _strips = new();
    private readonly Stack<Strip> _history = new();
    internal IReadOnlyList<Strip> Strips => _strips;
    internal Strip Latest => _history.Peek();
    private FrameSample _lastSample = null!;
    private long _cacheBytes;
    public int Width { get; }
    public int Height { get; private set; }
    public int KeepTop { get; private set; }
    public int KeepBottom { get; private set; }
    internal bool FollowsLatest => KeepBottom == Height;
    // Thumbnail review may temporarily move ViewTop without moving the captured page.
    internal int LiveTop { get; private set; }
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
        try { if (!Write(first, first.Height, new FrameSample(first), Side.Initial)) throw new IOException("Capture cache budget exceeded."); }
        catch { Dispose(); throw; }
    }

    public bool CanAppend(int height)
    {
        var total = (long)Height + height;
        return height > 0 && Count < MaxSegments && total <= MaxHeight && Width * total <= MaxPixels;
    }

    internal Bitmap ReadFirstFrame() => new(_strips.Single(s => s.Side == Side.Initial).Path);

    public bool Append(Bitmap current, FrameSample sample, int offset, Padding? confirmedEdges = null)
    {
        return offset > 0 && Track(current, sample, offset, confirmedEdges);
    }

    // Try the two ends and the original viewport only. Never scan a long capture on every wheel event.
    internal (int Top, FrameAlignment Alignment)? FindReference(FrameSample sample, CancellationToken token)
    {
        var body = FixedEdges == Padding.Empty ? sample : sample.ScrollingBody(FixedEdges);
        var initial = _strips.FindIndex(strip => strip.Side == Side.Initial);
        var start = _strips.Take(initial).Sum(strip => strip.Height);
        (int Top, FrameAlignment Alignment)? found = null;
        int? position = null;
        foreach (var top in new[] { 0, Tail, start }.Distinct())
        {
            if (top == LiveTop) continue;
            token.ThrowIfCancellationRequested();
            var strip = top == 0 ? _strips[0] : top == Tail ? _strips[^1] : _strips[initial];
            var saved = new FrameSample(Width, FrameHeight, File.ReadAllBytes(strip.Path + ".sample"));
            if (FixedEdges != Padding.Empty) saved = saved.ScrollingBody(FixedEdges);
            var match = FrameMatcher.Analyze(saved, body, token);
            if (match.Match.Kind == MatchKind.Uncertain) continue;
            var offset = match.Match.Kind == MatchKind.Reverse ? -match.Match.Offset : match.Match.Offset;
            // Require exact sampled overlap for nonlocal jumps. Reject conflicting repeated patterns.
            int bytes = (body.Height - Math.Abs(offset)) * FrameSample.Columns;
            if (!saved.Gray.AsSpan(Math.Max(0, offset) * FrameSample.Columns, bytes)
                    .SequenceEqual(body.Gray.AsSpan(Math.Max(0, -offset) * FrameSample.Columns, bytes))) continue;
            if (position.HasValue && position != top + offset) return null;
            position = top + offset;
            found = (top, match);
        }
        return found;
    }

    // A positive displacement moves down the page. Save only rows outside the known interval.
    internal bool Track(Bitmap current, FrameSample sample, int displacement, Padding? confirmedEdges = null,
        int? referenceTop = null)
    {
        var edges = Count == 1 ? confirmedEdges ?? FixedEdges : FixedEdges;
        if (current.Width != Width || sample.Width != Width || current.Height != FrameHeight ||
            sample.Height != FrameHeight || Math.Abs((long)displacement) >= FrameHeight - edges.Vertical) return false;

        var reference = referenceTop ?? LiveTop;
        if (reference < 0 || reference > Tail) return false;
        var next = reference + displacement;
        if (next >= 0 && next <= Tail)
        {
            _lastSample = sample;
            LiveTop = ViewTop = next;
            return true;
        }

        var above = next < 0;
        var growth = above ? -next : next - Tail;
        if (!CanAppend(growth)) return false;
        // Cache the outer fixed edge with the strip so undo can restore it.
        var rows = growth + (above ? edges.Top : edges.Bottom);
        using var strip = current.Clone(new Rectangle(0, above ? 0 : FrameHeight - rows, Width, rows),
            PixelFormat.Format32bppArgb);
        if (!Write(strip, growth, sample, above ? Side.Top : Side.Bottom)) return false;
        FixedEdges = edges;
        return true;
    }

    private bool Write(Bitmap strip, int height, FrameSample sample, Side side)
    {
        var path = Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".png");
        try
        {
            strip.Save(path, ImageFormat.Png);
            var bytes = new FileInfo(path).Length + sample.Gray.Length;
            if (_cacheBytes + bytes > MaxCacheBytes) { File.Delete(path); return false; }
            File.WriteAllBytes(path + ".sample", sample.Gray);
            var entry = new Strip(path, height, strip.Height, bytes, side);
            if (side == Side.Top)
            {
                // A trimmed endpoint stays on the same page row when new rows precede it.
                if (KeepTop != 0) KeepTop += height;
                KeepBottom += height;
                _strips.Insert(0, entry);
            }
            else
            {
                if (FollowsLatest) KeepBottom += height;
                _strips.Add(entry);
            }
            _history.Push(entry);
            Height += height;
            _cacheBytes += bytes;
            _lastSample = sample;
            LiveTop = ViewTop = side == Side.Top ? 0 : Tail;
            return true;
        }
        catch { File.Delete(path); File.Delete(path + ".sample"); throw; }
    }

    public bool Undo()
    {
        if (_strips.Count <= 1) return false;
        var last = Latest;
        var previous = _history.ElementAt(1);
        var sample = new FrameSample(Width, FrameHeight, File.ReadAllBytes(previous.Path + ".sample"));
        File.Delete(last.Path); File.Delete(last.Path + ".sample");
        _history.Pop();
        _strips.RemoveAt(last.Side == Side.Top ? 0 : Count - 1);
        Height -= last.Height;
        _cacheBytes -= last.Bytes;
        _lastSample = sample;
        LiveTop = ViewTop = previous.Side == Side.Top ? 0 : Tail;
        if (last.Side == Side.Top)
        {
            KeepTop = Math.Max(0, KeepTop - last.Height);
            KeepBottom = Math.Max(1, KeepBottom - last.Height);
        }
        else
        {
            KeepBottom = Math.Min(Height, KeepBottom);
            if (KeepTop >= KeepBottom) KeepTop = 0;
        }
        if (Count == 1) FixedEdges = Padding.Empty;
        return true;
    }

    internal void MoveView(int top) => ViewTop = Math.Clamp(top, 0, Tail);

    internal bool CanTrimView(bool above) => above
        ? ViewTop > KeepTop && ViewTop < KeepBottom
        : ViewTop + FrameHeight < KeepBottom && ViewTop + FrameHeight > KeepTop;

    internal void Trim(bool fromTop, int row)
    {
        if (fromTop) KeepTop = Math.Clamp(row, 0, KeepBottom - 1);
        else KeepBottom = Math.Clamp(row, KeepTop + 1, Height);
    }

    // Native output and the thumbnail use the same row mapping. Only the outermost
    // strips contribute a header/footer, and sidebars appear once in the initial frame.
    internal IEnumerable<(Strip Strip, int Origin, Rectangle Clip)> Layout(int top, int bottom)
    {
        var y = FixedEdges.Top;
        if (top < y) yield return (_strips[0], 0, new Rectangle(0, 0, Width, y));
        foreach (var strip in _strips)
        {
            if (y >= bottom) yield break;
            var initial = strip.Side == Side.Initial;
            var rows = initial ? strip.Height - FixedEdges.Vertical : strip.Height;
            if (y + rows > top)
            {
                var origin = strip.Side == Side.Bottom ? y : y - FixedEdges.Top;
                var left = initial ? 0 : FixedEdges.Left;
                var width = initial ? Width : Width - FixedEdges.Horizontal;
                yield return (strip, origin, new Rectangle(left, y, width, rows));
            }
            y += rows;
        }
        if (FixedEdges.Bottom > 0 && bottom > y)
            yield return (_strips[^1], Height - _strips[^1].StoredHeight, new Rectangle(0, y, Width, FixedEdges.Bottom));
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
            Bitmap? image = null;
            Strip? loaded = null;
            try
            {
                foreach (var (strip, origin, clip) in Layout(top, bottom))
                {
                    token.ThrowIfCancellationRequested();
                    if (loaded != strip)
                    {
                        image?.Dispose();
                        image = new Bitmap(strip.Path);
                        loaded = strip;
                    }
                    graphics.SetClip(new Rectangle(clip.X, clip.Y - top, clip.Width, clip.Height));
                    graphics.DrawImageUnscaled(image!, 0, origin - top);
                }
            }
            finally { image?.Dispose(); }
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    public void Dispose()
    {
        _history.Clear();
        _strips.Clear();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }
}
