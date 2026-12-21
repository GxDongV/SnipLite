using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SnipLite;

/// <summary>Resolution-independent 24-unit line icons shared by navigation, menus and capture tools.</summary>
internal static class FluentIcons
{
    private const int MaskSize = 96;
    private const int AtlasColumns = 10;
    // Tile order in Assets/ControlIcons.png, left to right and top to bottom.
    private static readonly Dictionary<string, int> MaskIndex = (
        """
        capture-copy crop rect ellipse arrow pen marker eraser
        text bold italic mosaic modebrush moderect modeline stroke-width
        anchors target crosshair mask magnifier magnifier-mask ocr qr
        translate swap language pin pin-history save copy clipboard
        copy-exit undo redo close close-all group group-switch eye
        opacity image image-reset history trash fit-image actual zoom-in
        zoom-out output folder folder-fast notification-save palette font keyboard
        keyboard-off cursor cursor-off cursor-through mouse mouse-left mouse-middle key-left
        key-right enter window minimize maximize restore shadow size
        tray startup admin backup log document hash code
        sound notification toast-success toast-error performance menu update about
        check chevron feedback tag app branch license exit
        pause resume plugin plugin-install mouse-right
        fill-mode
        """).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select((id, index) => (id, index)).ToDictionary(tile => tile.id, tile => tile.index, StringComparer.Ordinal);
    // GDI+ processes the source bitmap when tinting. Use one small mask per icon.
    private static readonly Lazy<Bitmap[]> ControlIcons = new(LoadMasks);

    private static Bitmap[] LoadMasks()
    {
        using var stream = typeof(FluentIcons).Assembly.GetManifestResourceStream("SnipLite.ControlIcons.png")!;
        using var image = new Bitmap(stream);
        var masks = new Bitmap[MaskIndex.Count];
        var palette = new ColorPalette(Enumerable.Range(0, 256).Select(i => Color.FromArgb(i, Color.White)).ToArray());

        var atlas = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var row = new int[MaskSize];
            var alpha = new byte[MaskSize];
            for (var i = 0; i < masks.Length; i++)
            {
                var tile = Tile(i);
                if (tile.Right > atlas.Width || tile.Bottom > atlas.Height)
                    throw new InvalidDataException($"Missing control icon tile {i}.");

                var mask = new Bitmap(MaskSize, MaskSize, PixelFormat.Format8bppIndexed);
                masks[i] = mask;
                mask.Palette = palette;
                CopyAlpha(atlas, tile, mask, row, alpha);
            }
        }
        catch
        {
            foreach (var mask in masks) mask?.Dispose();
            throw;
        }
        finally { image.UnlockBits(atlas); }
        return masks;
    }

    // Each palette index is the original alpha value. Plugin artwork stays in full color.
    private static void CopyAlpha(BitmapData atlas, Rectangle tile, Bitmap mask, int[] row, byte[] alpha)
    {
        var data = mask.LockBits(FullTile, ImageLockMode.WriteOnly, mask.PixelFormat);
        try
        {
            for (var y = 0; y < MaskSize; y++)
            {
                Marshal.Copy(atlas.Scan0 + (tile.Y + y) * atlas.Stride + tile.X * sizeof(int), row, 0, MaskSize);
                for (var x = 0; x < MaskSize; x++) alpha[x] = (byte)((uint)row[x] >> 24);
                Marshal.Copy(alpha, 0, data.Scan0 + y * data.Stride, MaskSize);
            }
        }
        finally { mask.UnlockBits(data); }
    }

    private static readonly Lazy<FontFamily> SettingsFont = new(() =>
    {
        try { return new FontFamily("Segoe Fluent Icons"); }
        catch (ArgumentException) { return new FontFamily("Segoe MDL2 Assets"); }
    });
    public static bool Supports(string id) => id is "step" or "rect" or "ellipse" or "arrow" or "pen" or "marker" or "eraser" or "text" or "mosaic" or "ocr" or "qr" or "translate" or "undo" or "redo" or "close" or "pin" or "save" or "copy";

    private static bool IsSettingsGlyph(string id) => id is "compare" or "aspect-ratio" or "ocr-done" or "ocr-copy"
        or "text-select" or "retention" or "image-file" or "plugin-catalog";

    internal static bool HasIcon(string id) => MaskIndex.ContainsKey(id) || IsSettingsGlyph(id) || id is "step" or "gear" or "settings" or "capture"
        or "fit-width" or "fit-height" or "fill" or "translation-view" or "translation-copy" or "finish"
        or "scroll-undo" or "scroll-close" or "trim-above" or "trim-below" or "retry" or "power";

    private sealed record Artwork(Rectangle Bounds);
    private static readonly ConditionalWeakTable<Bitmap, Artwork> ToolbarArtwork = new();

    private static readonly Rectangle FullTile = new(0, 0, MaskSize, MaskSize);
    private static Rectangle Tile(int index) =>
        new(index % AtlasColumns * MaskSize, index / AtlasColumns * MaskSize, MaskSize, MaskSize);

    // Ignore transparent padding and faint antialiasing when aligning the visible glyph.
    private static Rectangle MeasureInk(Bitmap image)
    {
        var tile = new Rectangle(Point.Empty, image.Size);
        var data = image.LockBits(tile, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var row = new int[tile.Width];
            var left = tile.Width;
            var top = tile.Height;
            var right = 0;
            var bottom = 0;
            for (var y = 0; y < tile.Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                for (var x = 0; x < row.Length; x++)
                {
                    if ((uint)row[x] >> 24 < 24) continue;
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x + 1);
                    bottom = y + 1;
                }
            }
            return right == 0 ? tile : Rectangle.FromLTRB(left, top, right, bottom);
        }
        finally { image.UnlockBits(data); }
    }

    internal static void DrawToolbarIcon(Graphics g, string id, Rectangle button, float scale, Color color, Image? plugin = null)
    {
        if (id == "modetext" && plugin is null)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(button.Left + button.Width / 2f, button.Top + button.Height / 2f);
            g.ScaleTransform(scale, scale);
            using var pen = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, 0, -6, 0, 2);
            g.DrawLine(pen, -3, -7, 3, -7);
            g.DrawLine(pen, -3, 2, 3, 2);
            pen.Width = 3;
            g.DrawLine(pen, -6.5f, 6.5f, 6.5f, 6.5f);
            g.Restore(state);
            return;
        }
        if (id == "modebrush" && plugin is null)
        {
            // The atlas tile has a flat top. Keep the whole stroke inside a 16-unit circle.
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using var pen = new Pen(color, 2 * scale);
            var radius = 7 * scale;
            g.DrawEllipse(pen, button.Left + button.Width / 2f - radius, button.Top + button.Height / 2f - radius,
                2 * radius, 2 * radius);
            g.Restore(state);
            return;
        }
        var artwork = plugin;
        if (artwork is null)
        {
            if (!MaskIndex.TryGetValue(MaskId(id), out var index))
            {
                Draw(g, id, Centered(button, 22 * scale, 22 * scale), color);
                return;
            }
            artwork = ControlIcons.Value[index];
        }
        var ink = artwork is Bitmap bitmap
            ? ToolbarArtwork.GetValue(bitmap, static image => new Artwork(MeasureInk(image))).Bounds
            : new Rectangle(Point.Empty, artwork.Size);

        // Give wide glyphs a little extra space without stretching their aspect ratio.
        var ratio = Math.Min(22f * scale / ink.Width, 16f * scale / ink.Height);
        var target = Centered(button, ink.Width * ratio, ink.Height * ratio);
        DrawArtwork(g, artwork, target, ink, color, toolbar: true, tint: plugin is null);
    }

    private static Rectangle Centered(Rectangle button, float width, float height)
    {
        var w = Math.Max(1, (int)Math.Round(width));
        var h = Math.Max(1, (int)Math.Round(height));
        return new Rectangle(button.X + (button.Width - w) / 2, button.Y + (button.Height - h) / 2, w, h);
    }

    public static void Draw(Graphics g, string id, RectangleF bounds, Color color)
    {
        if (id == "step")
        {
            var stepState = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var s = bounds.Height / 22f;
            using var pen = new Pen(color, 1.55f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.TranslateTransform(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            g.DrawEllipse(pen, -7.3f * s, -7.3f * s, 14.6f * s, 14.6f * s);
            g.DrawLine(pen, -1.8f * s, -2 * s, .5f * s, -3.5f * s);
            g.DrawLine(pen, .5f * s, -3.5f * s, .5f * s, 3.5f * s);
            g.Restore(stepState);
            return;
        }
        if (id is "gear" or "settings")
        {
            using var font = new Font(SettingsFont.Value, bounds.Height, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, "\uE713", font, Rectangle.Round(bounds), color, TextFormatFlags.NoPadding
                | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        if (MaskIndex.TryGetValue(MaskId(id), out var mask))
        {
            DrawArtwork(g, ControlIcons.Value[mask], Rectangle.Round(bounds), FullTile, color);
            return;
        }
        var state = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(bounds.X, bounds.Y); g.ScaleTransform(bounds.Width / 24, bounds.Height / 24);
            using var pen = new Pen(color, IsSettingsGlyph(id) ? 1.45f : 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            void Line(float x1, float y1, float x2, float y2) => g.DrawLine(pen, x1, y1, x2, y2);
            void Lines(params PointF[] points) => g.DrawLines(pen, points);
            void Box(float x, float y, float width, float height)
            {
                using var path = FluentDrawing.Rounded(new RectangleF(x, y, width, height), 2);
                g.DrawPath(pen, path);
            }
            void Corners()
            {
                Lines(new(8, 3), new(3, 3), new(3, 8)); Lines(new(16, 3), new(21, 3), new(21, 8));
                Lines(new(3, 16), new(3, 21), new(8, 21)); Lines(new(16, 21), new(21, 21), new(21, 16));
            }
            switch (id)
            {
                case "capture": Corners(); Line(9, 15, 15, 9); break;
                case "compare":
                    Box(3, 4, 18, 16);
                    Line(12, 4, 12, 20);
                    break;
                case "aspect-ratio":
                    Box(3, 5, 18, 14);
                    Lines(new(6.5f, 12), new(6.5f, 15.5f), new(10, 15.5f));
                    Lines(new(14, 8.5f), new(17.5f, 8.5f), new(17.5f, 12));
                    break;
                case "ocr-done":
                    Corners();
                    Lines(new(7, 12), new(10.5f, 15.5f), new(17, 9));
                    break;
                case "ocr-copy":
                    Lines(new(8, 3), new(3, 3), new(3, 8));
                    Lines(new(13, 3), new(18, 3), new(18, 8));
                    Lines(new(3, 13), new(3, 18), new(8, 18));
                    Line(7, 8, 14, 8);
                    Line(7, 12, 9, 12);
                    Box(12, 11, 9, 10);
                    break;
                case "text-select":
                    Line(12, 4, 12, 20);
                    Line(9, 4, 15, 4);
                    Line(9, 20, 15, 20);
                    Lines(new(8, 8), new(3, 8), new(3, 16), new(8, 16));
                    Lines(new(16, 8), new(21, 8), new(21, 16), new(16, 16));
                    break;
                case "retention":
                    Line(9, 19, 5, 19);
                    g.DrawArc(pen, 3, 15, 4, 4, 90, 90);
                    Line(3, 17, 3, 6);
                    g.DrawArc(pen, 3, 4, 4, 4, 180, 90);
                    Line(5, 4, 17, 4);
                    g.DrawArc(pen, 15, 4, 4, 4, 270, 90);
                    Line(19, 6, 19, 9);
                    Line(7, 2.5f, 7, 6); Line(15, 2.5f, 15, 6);
                    Line(3, 9, 19, 9);
                    g.DrawEllipse(pen, 11, 11, 10, 10);
                    Lines(new(16, 13.5f), new(16, 16), new(18, 17));
                    break;
                case "image-file":
                    Lines(new(5, 3), new(14, 3), new(19, 8), new(19, 21), new(5, 21), new(5, 3));
                    Lines(new(14, 3), new(14, 8), new(19, 8));
                    g.DrawEllipse(pen, 8, 8, 2, 2);
                    Lines(new(5, 18), new(10, 13), new(13, 16), new(15.5f, 13.5f), new(19, 17));
                    break;
                case "plugin-catalog":
                    Box(3, 3, 7, 7); Box(14, 3, 7, 7);
                    Box(3, 14, 7, 7); Box(14, 14, 7, 7);
                    break;
                case "trim-above":
                case "trim-below":
                    if (id == "trim-below") { g.TranslateTransform(0, 24); g.ScaleTransform(1, -1); }
                    Line(9, 3, 15, 9); Line(15, 3, 9, 9);
                    Line(2, 12, 22, 12);
                    Lines(new(5, 15), new(5, 21), new(19, 21), new(19, 15));
                    break;
                case "power":
                    g.DrawArc(pen, 3, 3, 18, 18, -58, 296);
                    Line(12, 2.5f, 12, 12);
                    break;
                case "fit-width":
                case "fit-height":
                    if (id == "fit-width")
                    {
                        g.TranslateTransform(12, 12);
                        g.RotateTransform(90);
                        g.TranslateTransform(-12, -12);
                    }
                    Line(5, 4, 19, 4);
                    Line(5, 20, 19, 20);
                    Line(12, 7, 12, 17);
                    Lines(new(9.5f, 9.5f), new(12, 7), new(14.5f, 9.5f));
                    Lines(new(9.5f, 14.5f), new(12, 17), new(14.5f, 14.5f));
                    break;
                default: Corners(); break;
            }
        }
        finally { g.Restore(state); }
    }

    private static string MaskId(string id) => id switch
    {
        "fill" => "fill-mode",
        "translation-view" => "eye",
        "translation-copy" => "copy",
        "finish" => "check",
        "scroll-undo" => "undo",
        "scroll-close" => "close",
        "retry" => "update",
        "quicksave" => "save",
        _ => id
    };

    private static void DrawArtwork(Graphics graphics, Image image, Rectangle bounds, Rectangle source, Color color,
        bool toolbar = false, bool tint = true)
    {
        var state = graphics.Save();
        try
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (toolbar) graphics.PixelOffsetMode = PixelOffsetMode.Half;
            if (!tint)
            {
                graphics.DrawImage(image, bounds, source, GraphicsUnit.Pixel);
                return;
            }
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix
            {
                Matrix00 = 0, Matrix11 = 0, Matrix22 = 0,
                Matrix33 = color.A / 255f,
                Matrix40 = color.R / 255f, Matrix41 = color.G / 255f, Matrix42 = color.B / 255f
            });
            graphics.DrawImage(image, bounds, source.X, source.Y,
                source.Width, source.Height, GraphicsUnit.Pixel, attributes);
        }
        finally { graphics.Restore(state); }
    }

    // Callers pass the source label before translating it.
    public static string? ForLabel(string label) => label switch
    {
        "首选项…" => "gear",
        "开机启动" => "startup",
        "以管理员身份开机启动" => "admin",
        "自动备份配置文件" => "backup",
        "保持快速响应" or "贴出新图片时闪烁" => "performance",
        "增强版托盘菜单" => "menu",
        "日志级别" => "log",
        "配置文件" or "记住上一次使用的图片扩展名" or "程序文件" => "document",
        "显示语言" => "language",
        "识别引擎" or "文字识别" or "识别文字" or "自动识别贴图中的文字" => "ocr",
        "文字识别完成后" => "ocr-done",
        HotkeyDefinitions.QuickOcrLabel => "ocr-copy",
        "贴图选字方式" => "text-select",
        "翻译服务" or "截图翻译" => "translate",
        "翻译显示方式" => "compare",
        "界面字体" or "字体" => "font",
        "主题颜色" or "颜色值" or "锚点描边颜色" or "阴影颜色" or "背景颜色" => "palette",
        "托盘图标" => "tray",
        "隐藏 HEX 颜色值开头的 #" => "hash",
        "Hex 颜色值大写" or "文本颜色" or "文件名" or "复制文本" => "text",
        "显示操作提示" or "当前版本" or "帮助" => "about",
        "选区前自动显示放大镜" or "放大镜中显示边框" => "magnifier",
        "放大镜倍数" or "平滑缩放" or "贴图缩放（滚轮 / +/-）" => "zoom-in",
        "边框宽度" or "最大窗口尺寸" => "size",
        "拖动选区时保持宽高比" => "aspect-ratio",
        "遮罩颜色" => "mask",
        "遮罩不透明度" or "默认不透明度" or "边框闪烁时使窗口半透明" or "调整透明度（滚轮 / +/-）" or "恢复 100% 不透明度" => "opacity",
        "显示锚点" or "页边距" => "anchors",
        "放大镜中显示遮罩" => "magnifier-mask",
        "放大镜中显示锚点" or "自动检测界面元素" or "使用截屏时的位置" => "target",
        "显示全屏十字线" or "显示单像素准心" or "复制坐标（截图中）" => "crosshair",
        "显示快捷键提示" or "在右键菜单显示助记键" or "启用全局快捷键" => "keyboard",
        "自动检测窗口" or "贴出新图片时激活" => "window",
        "隐藏 1×1 提示" or "预览" or "隐藏 / 显示所有贴图" => "eye",
        "捕捉鼠标指针" or "以鼠标指针为中心缩放" => "cursor",
        "完全禁用鼠标指针捕捉" => "cursor-off",
        "其他程序窗口激活时退出截屏" or "退出" => "exit",
        "可恢复的贴图数量" or "记录最近截图" or "截屏历史" => "history",
        "恢复历史贴图" => "pin-history",
        "截屏框选后" or "截屏：同时复制 Windows Bitmap 格式" => "capture-copy",
        HotkeyDefinitions.QuickCopyLabel => "copy-exit",
        "截图音效文件" => "sound",
        "复制到剪贴板时播放音效" or "忽略其他程序模拟的复制命令" or "贴图：同时复制 Windows Bitmap 格式" => "clipboard",
        "保存截图时播放音效" or "保存后自动关闭截图窗口" or "自动保存" or "另存为…" or "快速保存" => "save",
        "自动保存保留规则" => "retention",
        "复制图片时同时复制 PNG 文件" => "image-file",
        "禁用鼠标滚轮功能" or "使用鼠标滚轮缩放" => "mouse",
        "按 Esc 时弹出确认对话框" or "问题反馈" => "feedback",
        "截屏时屏蔽左 Win 键" => "key-left",
        "截屏时屏蔽右 Win 键" => "key-right",
        "左键双击" or "左键单击" or "左键单击托盘图标" or "左键双击托盘图标" => "mouse-left",
        "右键单击" => "mouse-right",
        "中键单击" => "mouse-middle",
        "回车键" => "enter",
        "窗口阴影" => "shadow",
        "快速缩略图宽度" or "图片最大宽度" => "fit-width",
        "快速缩略图高度" => "fit-height",
        "缩略图接受重置操作" or "重置贴图" => "image-reset",
        "切换分组时自动闪烁贴图" or "移动到分组" => "group",
        "拖放操作时保留原始图" or "复制图像" => "copy",
        "文字转图片" or "JPEG 图像质量" or "快速缩略图" => "image",
        "总是忽略 HTML 格式" or "运行环境" => "code",
        "不把文件路径转化成贴图" or "自动保存路径" => "folder",
        "显示操作通知" => "notification",
        "快速保存时显示通知" => "notification-save",
        "快速保存路径" => "folder-fast",
        "关闭贴图" or "关闭" => "close",
        "发布版本" => "tag",
        "检查更新" or "重新启动" => "update",
        "更新状态" => "check",
        "程序" => "app",
        "GitHub 项目" => "branch",
        "开源许可证" => "license",
        "插件安装" => "plugin-install",
        "插件目录" => "plugin-catalog",
        "截屏" => "capture",
        "自定义截屏" or "自定义截屏…" => "crop",
        "贴图" or "贴图 / 恢复贴图" or "贴到屏幕" => "pin",
        "切换到另一贴图分组" => "group-switch",
        "关闭全部贴图" => "close-all",
        "清空截屏历史" => "trash",
        "禁用快捷键" => "keyboard-off",
        "二维码识别" or "识别二维码" => "qr",
        "鼠标穿透开关" => "cursor-through",
        "原始大小" => "fit-image",
        "复制到剪贴板" => "copy",
        _ => null
    };
}
