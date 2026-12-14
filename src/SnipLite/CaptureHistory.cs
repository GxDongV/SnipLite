using System.Drawing.Imaging;

namespace SnipLite;

internal sealed class CaptureHistory
{
    internal sealed class Entry
    {
        private readonly byte[]? _png;
        internal FileInfo? File { get; }
        public Rectangle Bounds { get; }
        public DateTime Time { get; }
        public long Length => _png?.LongLength ?? File!.Length;
        public byte[] Png => _png ?? System.IO.File.ReadAllBytes(File!.FullName);

        public Entry(byte[] png, Rectangle bounds, DateTime time) => (_png, Bounds, Time) = (png, bounds, time);
        internal Entry(FileInfo file, Rectangle bounds, DateTime time) => (File, Bounds, Time) = (file, bounds, time);

        public Bitmap Image()
        {
            using Stream stream = _png != null ? new MemoryStream(_png) : File!.OpenRead();
            using var image = new Bitmap(stream);
            return new Bitmap(image);
        }
    }

    private readonly List<Entry> _entries = new();
    private readonly string? _folder;
    public IReadOnlyList<Entry> Entries => _entries;
    internal static string DefaultFolder => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "SnipLite", "CaptureHistory");

    internal CaptureHistory(string? folder = null)
    {
        _folder = folder;
        if (folder == null || !Directory.Exists(folder)) return;
        try
        {
            // Only enumerate our own names. Decode pixels on demand for the visible page.
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("Snip_*.png"))
            {
                if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length == 0) continue;
                var parts = Path.GetFileNameWithoutExtension(file.Name).Split('_');
                if (parts.Length != 7 || !Guid.TryParseExact(parts[6], "N", out _) ||
                    !long.TryParse(parts[1], out var ticks) || ticks <= 0 || ticks >= DateTime.MaxValue.Ticks ||
                    !int.TryParse(parts[2], out var x) || !int.TryParse(parts[3], out var y) ||
                    !int.TryParse(parts[4], out var w) || !int.TryParse(parts[5], out var h) || w <= 0 || h <= 0) continue;
                _entries.Add(new Entry(file, new Rectangle(x, y, w, h), new DateTime(ticks, DateTimeKind.Utc).ToLocalTime()));
            }
            _entries.Sort((a, b) => b.Time.ToUniversalTime().CompareTo(a.Time.ToUniversalTime()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write("无法读取截屏历史", ex);
        }
    }

    internal static byte[] Encode(Bitmap image)
    {
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    public void Add(Bitmap image, Rectangle bounds, int limit, byte[]? encoded = null)
    {
        if (limit == 0) { Trim(0); return; }
        var bytes = encoded ?? Encode(image);
        var time = DateTime.Now;
        var entry = new Entry(bytes, bounds, time);
        if (_folder != null)
        {
            try
            {
                Directory.CreateDirectory(_folder);
                var name = FormattableString.Invariant($"Snip_{time.ToUniversalTime().Ticks}_{bounds.X}_{bounds.Y}_{bounds.Width}_{bounds.Height}_{Guid.NewGuid():N}.png");
                var path = Path.Combine(_folder, name);
                var staged = path + ".tmp";
                try
                {
                    File.WriteAllBytes(staged, bytes);
                    File.Move(staged, path);
                }
                finally { if (File.Exists(staged)) File.Delete(staged); }
                entry = new Entry(new FileInfo(path), bounds, time);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Keep the in-memory fallback available if the user's drive is full.
                AppLog.Write("无法写入截屏历史", ex);
            }
        }
        _entries.Insert(0, entry);
        Trim(limit);
    }

    public void Trim(int limit)
    {
        if (_entries.Count > limit) Remove(_entries.Skip(limit));
    }

    internal void Restore(IEnumerable<Entry> entries, int limit)
    {
        if (_folder == null) _entries.Clear();
        _entries.AddRange(entries);
        _entries.Sort((a, b) => b.Time.ToUniversalTime().CompareTo(a.Time.ToUniversalTime()));
        Trim(limit);
    }

    internal int Remove(IEnumerable<Entry> selection)
    {
        var requested = selection.ToHashSet();
        return _entries.RemoveAll(entry =>
        {
            if (!requested.Contains(entry)) return false;
            try { entry.File?.Delete(); return true; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Write("无法移除截屏历史", ex);
                return false;
            }
        });
    }

    public void Clear() => Trim(0);
}
