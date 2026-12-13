using System.Drawing.Drawing2D;

namespace SnipLite;

/// <summary>
/// The floating toolbar under the selection, drawn and hit-tested by hand.
/// Layout follows Snipaste: one row of tools / actions, plus a second row with
/// the active tool's options (line width, current colour, palette).
/// </summary>
internal sealed class AnnotationBar
{
    internal static readonly (string Id, string Label)[] BuiltInButtons =
    {
        ("rect", "矩形（R）"), ("ellipse", "椭圆（E）"), ("arrow", "箭头（A）"),
        ("pen", "铅笔（P）"), ("marker", "马克笔（H）"), ("mosaic", "马赛克（M）"),
        ("text", "文字（T）"), ("eraser", "橡皮擦（X），仅擦除标注"), ("undo", "撤销（Ctrl+Z）"), ("redo", "重做（Ctrl+Y）"),
        ("ocr", "文字识别"), ("translate", "截图翻译"), ("qr", "二维码识别"),
        ("close", "取消"), ("pin", "贴图"), ("save", "保存"), ("copy", "复制")
    };
    public IReadOnlySet<string> HiddenButtons { get; set; } = new HashSet<string>();
    public IReadOnlyList<string> ButtonOrder { get; set; } = [];
    public IReadOnlyList<(string Id, string Title, Image? Icon)> PluginButtons { get; set; } = Array.Empty<(string, string, Image?)>();
    /// <summary>Snipaste's palette: 11 columns x 2 rows, saturated then pastel.</summary>
    public static readonly Color[] Palette =
    {
        Color.FromArgb(0, 0, 0),
        Color.FromArgb(74, 74, 74),
        Color.FromArgb(120, 40, 40),
        Color.FromArgb(229, 57, 53),
        Color.FromArgb(240, 74, 16),
        Color.FromArgb(247, 148, 29),
        Color.FromArgb(253, 216, 53),
        Color.FromArgb(76, 175, 80),
        Color.FromArgb(0, 172, 193),
        Color.FromArgb(33, 120, 220),
        Color.FromArgb(140, 60, 200),

        Color.FromArgb(255, 255, 255),
        Color.FromArgb(205, 205, 205),
        Color.FromArgb(216, 146, 110),
        Color.FromArgb(248, 187, 208),
        Color.FromArgb(255, 204, 128),
        Color.FromArgb(255, 241, 118),
        Color.FromArgb(197, 225, 165),
        Color.FromArgb(128, 222, 190),
        Color.FromArgb(129, 212, 250),
        Color.FromArgb(179, 157, 219),
        Color.FromArgb(225, 190, 231)
    };

    internal const int RowButtonSize = 34;
    internal const int SecondaryRowHeight = 44;
    private const int SecondaryRowGap = 4;
    private const int Gap = 2;
    private const int Pad = 5;
    private const int SwatchWidth = 22;
    private const int SwatchHeight = 20;
    private const int SwatchGap = 2;
    private const int SwatchInset = 2;
    private static readonly int[] CommonColors = [0, 1, 3, 5, 6, 7, 9, 10, 11, 12, 14, 15, 16, 17, 19, 20];
    private const int Group = 9;

    private static Color IconColor => AppTheme.Current.Text;
    private static Color Divider => AppTheme.Current.Border;

    /// <summary>Snipaste's default theme blue, also the fallback accent colour.</summary>
    public static readonly Color DefaultAccent = Color.FromArgb(0, 145, 234);

    private readonly List<(Rectangle Rect, string Id)> _items = new();
    private readonly List<Rectangle> _dividers = new();

    private Rectangle _main;
    private Rectangle _options;
    private Rectangle _message;

    public bool OcrMode { get; set; }
    public CaptureAction EnterAction { get; set; } = CaptureAction.None;
    public bool TranslationMode { get; set; }
    public int AttachedPanelHeight { get; set; }
    public bool OcrCopyVisible { get; set; }
    public bool CanUndo { get; set; }
    public bool CanRedo { get; set; }
    private string _rawStatus = "";
    private Func<string>? _localizedStatus;
    public string Status { get => _localizedStatus?.Invoke() ?? _rawStatus; set { _localizedStatus = null; _rawStatus = value; } }
    public void SetStatus(Func<string> status) => _localizedStatus = status;
    private string StatusLine => Status.Replace('\r', ' ').Replace('\n', ' ');
    private const TextFormatFlags StatusTextFlags =
        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
    internal InterfaceTypography Typography { get; set; } = InterfaceTypography.Default;
    internal Font CreateInterfaceFont() => Typography.CreatePixelFont(Scale);
    private string? StatusCopyAction => OcrMode && OcrCopyVisible ? "ocrtextcopy" : ResultCopyVisible ? "resultcopy" : null;

    private int ResultButtonWidth()
    {
        using var font = CreateInterfaceFont();
        var label = OcrMode ? UiText.T("复制文字") : UiText.T("复制");
        var width = Math.Max(TextRenderer.MeasureText(label, font).Width, TextRenderer.MeasureText(UiText.T("已复制"), font).Width);
        return Math.Clamp(width + Px(18), Px(OcrMode ? 80 : 56), Px(150));
    }
    public bool ResultCopyVisible { get; set; }
    public bool ResultCopied { get; set; }

    public ToolKind Tool { get; set; } = ToolKind.None;
    public Color Color { get; set; } = Palette[3];
    public float StrokeWidth { get; set; } = 3f;
    public string FontFamily { get; set; } = "Microsoft YaHei UI";
    public float FontSize { get; set; } = 16f;
    public ArrowStyle ArrowStyle { get; set; }
    public float MarkerWidth { get; set; } = 24;
    public float BrushWidth { get; set; } = 28;
    public int MarkerOpacity { get; set; } = 50;
    public int MosaicBlock { get; set; } = 12;
    public bool MarkerRectangle { get; set; }
    public bool MosaicRectangle { get; set; } = true;
    public bool EraserRectangle { get; set; }
    public bool RectangleMode => Tool switch
    {
        ToolKind.Marker => MarkerRectangle,
        ToolKind.Mosaic => MosaicRectangle,
        ToolKind.Eraser => EraserRectangle,
        _ => false
    };

    /// <summary>Theme colour: the active-tool band and the bar border.</summary>
    public Color Accent { get; set; } = DefaultAccent;

    /// <summary>Shapes are outlines by default; the second cell of row 2 fills them.</summary>
    public bool Fill { get; set; }

    public bool Bold { get; set; }
    public bool Italic { get; set; }

    /// <summary>UI scale (physical pixels per 96 dpi).</summary>
    public float Scale { get; set; } = 1f;

    public Rectangle Bounds { get; private set; }
    public Rectangle MainBounds => _main;
    public Rectangle OptionsBounds => _options;
    internal string? HoveredItem { get; set; }
    internal string? PressedItem { get; set; }
    public Rectangle MessageBounds => _message;
    internal int AttachedPanelTop => Bounds.Bottom + Px(SecondaryRowGap);

    public bool Visible => _items.Count > 0 || _message.Height > 0;
    internal IReadOnlyList<(Rectangle Rect, string Id)> Items => _items;

    private int Px(int value) => (int)Math.Round(value * Scale);

    private bool ShowsFill => Tool is ToolKind.Rectangle or ToolKind.Ellipse;

    private bool ShowsTextStyle => Tool == ToolKind.Text;

    internal IEnumerable<string> OrderedButtons(bool includeUnavailable = false)
    {
        var defaults = BuiltInButtons.TakeWhile(button => button.Id != "close").Select(button => button.Id)
            .Concat(PluginButtons.Select(button => button.Id))
            .Concat(BuiltInButtons.SkipWhile(button => button.Id != "close").Select(button => button.Id));
        if (ButtonOrder.Count == 0) return defaults;
        var available = defaults.ToHashSet(StringComparer.Ordinal);
        var order = ButtonOrder.Concat(defaults.Where(id => !id.Contains('/')))
            .Distinct(StringComparer.Ordinal).Where(id => includeUnavailable || available.Contains(id)).ToList();
        var missingPlugins = PluginButtons.Select(button => button.Id).Except(order, StringComparer.Ordinal).ToArray();
        if (missingPlugins.Length == 0) return order;

        var insertion = order.FindLastIndex(id => id.Contains('/'));
        if (insertion < 0) insertion = order.FindLastIndex(id => ButtonGroup(id) < 3);
        order.InsertRange(insertion + 1, missingPlugins);
        return order;
    }

    internal string? EnterActionLabel(string id) => (EnterAction, id) switch
    {
        (CaptureAction.Copy, "copy") => UiText.T("复制截图"),
        (CaptureAction.Pin, "pin") => UiText.T("贴图"),
        (CaptureAction.QuickSave, "quicksave") => UiText.T("快速保存"),
        _ => null
    };

    internal static int ButtonGroup(string id) => id switch
    {
        "rect" or "ellipse" or "arrow" or "pen" or "marker" or "mosaic" or "text" or "eraser" => 0,
        "undo" or "redo" => 1,
        "ocr" or "translate" or "qr" => 2,
        "close" or "pin" or "save" or "copy" or "quicksave" => 4,
        _ => 3
    };

    internal float ActiveWidth
    {
        get => Tool switch
        {
            ToolKind.Marker => MarkerWidth,
            ToolKind.Mosaic or ToolKind.Eraser => BrushWidth,
            _ => StrokeWidth
        };
        set
        {
            if (Tool == ToolKind.Marker) MarkerWidth = value;
            else if (Tool is ToolKind.Mosaic or ToolKind.Eraser) BrushWidth = value;
            else StrokeWidth = value;
        }
    }

    internal Shape StartShape(Point start, float pixelScale)
    {
        var shape = Shape.Create(Tool, start, Color, ActiveWidth * pixelScale);
        shape.Fill = Fill;
        if (shape is ArrowShape arrow) arrow.Style = ArrowStyle;
        if (shape is MosaicShape mosaic) mosaic.Block = Math.Max(2, (int)Math.Round(MosaicBlock * pixelScale));
        if (shape is StrokeAreaShape area) area.Rectangular = RectangleMode;
        if (shape is MarkerShape marker) marker.Opacity = MarkerOpacity;
        return shape;
    }

    public void Clear()
    {
        _items.Clear();
        _dividers.Clear();
        Bounds = Rectangle.Empty;
        _main = Rectangle.Empty;
        _options = Rectangle.Empty;
    }

    internal bool DockedOptions { get; init; }

    public void Layout(Rectangle selection, Size screen, Point origin = default)
    {
        selection.Offset(-origin.X, -origin.Y);
        _items.Clear();
        _dividers.Clear();

        var button = Px(RowButtonSize);
        var gap = Px(Gap);
        var rowGap = Px(SecondaryRowGap);
        using var actionFont = CreateInterfaceFont();
        var showsPalette = !OcrMode && Tool is not (ToolKind.None or ToolKind.Eraser or ToolKind.Mosaic);
        var rowHeight = Math.Max(Px(SecondaryRowHeight), (int)Math.Ceiling(actionFont.Size * 1.4f) + Px(10));
        var pad = Px(Pad);
        var group = Px(Group);
        var rowLimit = DockedOptions ? screen.Width : Math.Max(button + 2 * pad, screen.Width - Px(4));

        var showOptions = !OcrMode && Tool != ToolKind.None;

        // ---------------------------------------------------------- row 1
        var x = pad;
        var y = pad;

        void Add(int left, int top, int width, int height, string id)
            => _items.Add((new Rectangle(left, top, width, height), id));

        var previousGroup = -1;
        var commands = DockedOptions ? Enumerable.Empty<string>() : OrderedButtons();
        if (!DockedOptions && EnterAction == CaptureAction.QuickSave) commands = commands.Append("quicksave");
        foreach (var id in commands)
        {
            if (HiddenButtons.Contains(id)) continue;
            var currentGroup = ButtonGroup(id);
            if (previousGroup >= 0 && previousGroup != currentGroup && x + group * 2 + button + pad <= rowLimit)
            {
                x += group - gap;
                _dividers.Add(new Rectangle(x, y + pad, 1, button - pad * 2));
                x += group;
            }
            if (x > pad && x + button + pad > rowLimit) { x = pad; y += button + gap; }
            Add(x, y, button, button, id);
            x += button + gap;
            previousGroup = currentGroup;
        }

        var mainWidth = DockedOptions ? rowLimit : Math.Min(rowLimit, Math.Max(Px(240),
            _items.Select(i => i.Rect.Right + pad).DefaultIfEmpty(0).Max()));
        var mainHeight = _items.Count == 0 ? 0 : y + button + pad;

        _main = new Rectangle(0, 0, mainWidth, mainHeight);

        var totalHeight = mainHeight;

        // ---------------------------------------------------------- row 2
        if (showOptions)
        {
            var oy = mainHeight > 0 ? mainHeight + rowGap : 0;
            var ox = pad;
            var rowTop = oy;
            var right = 0;

            void Wrap()
            {
                rowTop += rowHeight;
                ox = pad;
            }

            void Divider2()
            {
                if (ox == pad || ox + group * 2 + button + pad > rowLimit) return;
                ox += group - gap;
                _dividers.Add(new Rectangle(ox, rowTop + pad + (rowHeight - button) / 2, 1, button - pad * 2));
                ox += group;
            }

            void Option(string id, int width = RowButtonSize)
            {
                var optionWidth = Math.Min(Px(width), rowLimit - 2 * pad);
                if (ox + optionWidth + pad > rowLimit) Wrap();
                Add(ox, rowTop + (rowHeight - button) / 2, optionWidth, button, id);
                right = Math.Max(right, ox + optionWidth + pad);
                ox += optionWidth + gap;
            }

            if (!ShowsTextStyle) Option("width", 48);
            if (Tool is ToolKind.Marker or ToolKind.Mosaic or ToolKind.Eraser)
            {
                Option("modebrush");
                Option("moderect");
            }
            if (Tool == ToolKind.Marker) Option("opacity", 125);
            if (Tool == ToolKind.Mosaic) Option("strength", 125);
            if (Tool == ToolKind.Arrow) Option("arrowstyle", 70);

            if (ShowsFill)
            {
                Divider2();
                Option("fill");
            }

            if (ShowsTextStyle)
            {
                Divider2();
                Option("bold");
                Option("italic");
                Option("fontfamily", 156);
                Option("fontsize", 58);
            }

            if (showsPalette)
            {
                var spacing = Px(SwatchGap);
                var swatchWidth = Px(SwatchWidth);
                var swatchHeight = Px(SwatchHeight);
                var pitch = swatchWidth + spacing;
                var currentSize = 2 * swatchHeight;
                var rowLength = CommonColors.Length / 2;
                var fullGridWidth = rowLength * pitch - spacing;
                if (ox + group * 2 + currentSize + gap + fullGridWidth + pad <= rowLimit) Divider2();
                if (ox + currentSize + pad > rowLimit) Wrap();

                Add(ox, rowTop + (rowHeight - currentSize) / 2, currentSize, currentSize, "colorcur");
                right = Math.Max(right, ox + currentSize + pad);
                ox += currentSize + Px(4);

                var columns = Math.Clamp((rowLimit - ox - pad + spacing) / pitch, 0, rowLength);
                if (columns > 0)
                {
                    var top = rowTop + (rowHeight - (2 * swatchHeight + spacing)) / 2;
                    for (var row = 0; row < 2; row++)
                    {
                        for (var column = 0; column < columns; column++)
                        {
                            var colorIndex = CommonColors[row * rowLength + column];
                            Add(ox + column * pitch, top + row * (swatchHeight + spacing), swatchWidth, swatchHeight,
                                "color" + colorIndex);
                        }
                    }
                    right = Math.Max(right, ox + columns * pitch - spacing + pad);
                }
            }

            _options = new Rectangle(0, oy, DockedOptions ? rowLimit : right, rowTop - oy + rowHeight);
            totalHeight = _options.Bottom;
        }
        else
        {
            _options = Rectangle.Empty;
        }

        _message = Rectangle.Empty;
        var status = StatusLine;
        if (status.Length > 0)
        {
            using var font = CreateInterfaceFont();
            var maxWidth = DockedOptions ? rowLimit : Math.Max(1, Math.Min(mainWidth, screen.Width - Px(4)));
            var height = DockedOptions ? Math.Max(Px(38), rowHeight - Px(6)) : rowHeight;
            var buttonInset = (height - button) / 2;
            var closeSpace = DockedOptions ? button + Px(4) : 0;
            var copyAction = StatusCopyAction;
            var copyInset = Px(6);
            var textPadding = Px(10);
            var copyWidth = copyAction is null ? 0 :
                Math.Min(ResultButtonWidth(), Math.Max(0, maxWidth - closeSpace - textPadding - 2 * copyInset - 1));
            var horizontalSpace = copyWidth > 0 ? textPadding + copyWidth + 2 * copyInset : 2 * textPadding;
            var width = DockedOptions ? maxWidth : Math.Min(maxWidth,
                TextRenderer.MeasureText(status, font, Size.Empty, StatusTextFlags).Width + horizontalSpace);
            var messageTop = totalHeight > 0 ? totalHeight + rowGap : 0;
            _message = new Rectangle(0, messageTop, width, height);
            if (DockedOptions)
                Add(_message.Right - button - copyInset, _message.Top + buttonInset, button, button, "close");
            if (copyAction is not null && copyWidth > 0)
                Add(_message.Right - closeSpace - copyWidth - copyInset, _message.Top + buttonInset,
                    copyWidth, button, copyAction);
            totalHeight = _message.Bottom;
        }

        if (DockedOptions)
        {
            Bounds = new Rectangle(0, 0, screen.Width, totalHeight);
            return;
        }

        var left = selection.Left + (selection.Width - mainWidth) / 2;
        var placementHeight = totalHeight + (AttachedPanelHeight > 0 ? rowGap + AttachedPanelHeight : 0);
        // Leave room for the standard secondary rows so opening one does not move the main row.
        var reserve = Math.Max(placementHeight, mainHeight + 2 * (rowHeight + rowGap));
        var lastTop = Math.Max(2, screen.Height - reserve - 2);
        var belowSelection = selection.Bottom + Px(10);
        var aboveSelection = selection.Top - reserve - Px(10);
        var topPos = belowSelection <= lastTop ? belowSelection : aboveSelection >= 2 ? aboveSelection : lastTop;

        left = Math.Clamp(left, 2, Math.Max(2, screen.Width - mainWidth - 2));
        var optionsLeft = Math.Clamp(left, 2, Math.Max(2, screen.Width - _options.Width - 2));
        topPos = Math.Clamp(topPos, 2, lastTop);
        left += origin.X;
        optionsLeft += origin.X;
        topPos += origin.Y;

        Bounds = Rectangle.FromLTRB(Math.Min(left, optionsLeft), topPos,
            Math.Max(left + Math.Max(mainWidth, _message.Width), optionsLeft + _options.Width), topPos + totalHeight);
        var options = _options;
        for (var i = 0; i < _items.Count; i++)
        {
            var (rect, id) = _items[i];
            rect.Offset(options.Contains(rect) ? optionsLeft : left, topPos);
            _items[i] = (rect, id);
        }
        for (var i = 0; i < _dividers.Count; i++)
        {
            var divider = _dividers[i];
            divider.Offset(options.Contains(divider) ? optionsLeft : left, topPos);
            _dividers[i] = divider;
        }
        _main.Offset(left, topPos);
        _options.Offset(optionsLeft, topPos);
        _message.Offset(left, topPos);
    }

    public string? HitTest(Point point)
    {
        foreach (var item in _items)
            if (item.Rect.Contains(point))
                return item.Id;

        return null;
    }

    public Rectangle ItemBounds(string id) => _items.FirstOrDefault(item => item.Id == id).Rect;

    public void SetSlider(string id, Point point)
    {
        var rect = ItemBounds(id);
        var fraction = Math.Clamp((point.X - rect.Left - Px(8)) / (float)Math.Max(1, rect.Width - Px(48)), 0, 1);
        if (id == "opacity") MarkerOpacity = (int)Math.Round(5 + fraction * 95);
        if (id == "strength") MosaicBlock = (int)Math.Round(2 + fraction * 38);
    }

    public static string Hint(string? id, bool ocrMode) => id switch
    {
        "undo" => UiText.T("撤销（Ctrl+Z）"),
        "redo" => UiText.T("重做（Ctrl+Y）"),
        "fill" => UiText.T("实心 / 空心"),
        "ocr" => ocrMode ? UiText.T("退出文字选择（Esc）") : UiText.T("识别文字（OCR）"),
        "qr" => UiText.T("识别二维码 / 条码"),
        "translate" => UiText.T("截图翻译（默认英语 → 中文）"),
        "copy" => ocrMode ? UiText.T("复制截图") : UiText.T("复制截图（Ctrl+C）"),
        "close" => ocrMode ? UiText.T("取消截图") : UiText.T("取消截图（Esc）"),
        "pin" => UiText.T("贴图（Ctrl+T）"), "save" => UiText.T("另存为（Ctrl+S）"),
        "rect" => UiText.T("矩形（R）"), "ellipse" => UiText.T("椭圆（E）"), "arrow" => UiText.T("箭头（A）"),
        "pen" => UiText.T("铅笔（P）"), "marker" => UiText.T("马克笔（H）"), "text" => UiText.T("文字（T）"),
        "mosaic" => UiText.T("马赛克（M）"), "eraser" => UiText.T("橡皮擦（X），仅擦除标注"),
        "fontfamily" => UiText.T("选择字体"), "fontsize" => UiText.T("设置字号（可输入数值）"),
        "colorcur" => UiText.T("选择颜色"), "width" => UiText.T("设置线宽 / 笔刷大小"),
        "modeline" => UiText.T("线段模式"), "modebrush" => UiText.T("涂抹模式"), "moderect" => UiText.T("框选模式"),
        "opacity" => UiText.T("拖动调整马克笔不透明度"), "strength" => UiText.T("拖动调整马赛克程度"),
        "arrowstyle" => UiText.T("箭头样式"), "bold" => UiText.T("粗体"), "italic" => UiText.T("斜体"),
        "resultcopy" => UiText.T("复制二维码 / 条码完整内容"),
        "ocrtextcopy" => UiText.T("复制选中文字，未选字时复制全部识别结果"),
        _ => ""
    };

    internal bool ItemSelected(string id)
    {
        if (OcrMode) return id == "ocr";
        if (id.StartsWith("color", StringComparison.Ordinal) && int.TryParse(id.AsSpan(5), out var index)
            && index >= 0 && index < Palette.Length)
            return Color.ToArgb() == Palette[index].ToArgb();

        return id switch
        {
            "rect" => Tool == ToolKind.Rectangle,
            "ellipse" => Tool == ToolKind.Ellipse,
            "arrow" => Tool == ToolKind.Arrow,
            "pen" => Tool == ToolKind.Pen,
            "marker" => Tool == ToolKind.Marker,
            "eraser" => Tool == ToolKind.Eraser,
            "text" => Tool == ToolKind.Text,
            "mosaic" => Tool == ToolKind.Mosaic,
            "translate" => TranslationMode,
            "bold" => Bold,
            "italic" => Italic,
            "fill" => Fill,
            "moderect" => RectangleMode,
            "modebrush" or "modeline" => !RectangleMode,
            _ => false
        };
    }

    public void Render(Graphics g, float mainProgress = 1, float optionsProgress = 1)
    {
        if (_items.Count == 0 && _message.Height == 0) return;
        if (DockedOptions) FluentDrawing.DockedRow(g, Bounds);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (_main.Height > 0) FluentDrawing.Toolbar(g, _main, Scale, mainProgress);

        if (!DockedOptions && _options.Height > 0)
            FluentDrawing.Toolbar(g, _options, Scale, optionsProgress);

        if (_message.Height > 0)
        {
            if (!DockedOptions) FluentDrawing.Toolbar(g, _message, Scale);
            using var font = CreateInterfaceFont();
            var text = Rectangle.Inflate(_message, -Px(10), 0);
            var firstAction = StatusCopyAction ?? (DockedOptions ? "close" : null);
            if (firstAction is not null && ItemBounds(firstAction) is { Width: > 0 } action)
                text.Width = action.Left - Px(6) - text.Left;
            if (text.Width > 0)
                TextRenderer.DrawText(g, StatusLine, font, text, IconColor, StatusTextFlags | TextFormatFlags.EndEllipsis);
        }
        foreach (var (rect, id) in _items)
        {
            var hovered = id == HoveredItem;
            var pressed = id == PressedItem;
            if (PluginButtons.FirstOrDefault(p => p.Id == id) is { Id: not null } plugin)
            {
                FluentDrawing.ToolbarButton(g, rect, Scale, false, hovered, pressed);
                FluentIcons.DrawToolbarIcon(g, "plugin", rect, Scale, IconColor, plugin.Icon);
                continue;
            }
            if (DockedOptions && id == "close")
            {
                FluentDrawing.ToolbarButton(g, rect, Scale, false, hovered, pressed);
                FluentDrawing.ToolbarGlyph(g, id, rect, Scale, IconColor);
                continue;
            }
            if (id is "resultcopy" or "ocrtextcopy")
            {
                var (background, foreground) = AppTheme.AccentButtonColors(Accent);
                FluentDrawing.Surface(g, Rectangle.Inflate(rect, -Px(2), -Px(2)), Px(5), background);
                using var font = CreateInterfaceFont();
                TextRenderer.DrawText(g, ResultCopied ? UiText.T("已复制") : id == "ocrtextcopy" ? UiText.T("复制文字") : UiText.T("复制"), font, rect, foreground,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                continue;
            }
            if (id.StartsWith("color", StringComparison.Ordinal))
            {
                var current = id == "colorcur";
                var swatch = current ? Color : Palette[int.Parse(id.AsSpan(5))];
                DrawSwatch(g, rect, swatch, current, hovered, pressed);
                continue;
            }

            if (id == "width")
            {
                DrawWidth(g, rect);
                continue;
            }
            if (id is "fontfamily" or "fontsize" or "arrowstyle")
            {
                var theme = AppTheme.Current;
                var textRect = FluentChooser.DrawField(g, rect, Scale,
                    FluentDrawing.ButtonSurface(theme.Field, false, hovered, pressed), theme.Border);
                if (id == "arrowstyle")
                {
                    var arrow = new ArrowShape { Start = new Point(textRect.Left + Px(2), textRect.Top + textRect.Height / 2), End = new Point(textRect.Right - Px(2), textRect.Top + textRect.Height / 2), Width = 1.6f * Scale, Color = IconColor, Style = ArrowStyle };
                    using var dummy = new Bitmap(1, 1); arrow.Render(g, dummy);
                }
                else
                {
                    using var font = new Font("Microsoft YaHei UI", 12 * Scale, GraphicsUnit.Pixel);
                    var label = id == "fontfamily" ? FontFamily : FontSize.ToString("0.#");
                    TextRenderer.DrawText(g, label, font, textRect, theme.Text,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                continue;
            }
            if (id is "opacity" or "strength") { DrawSlider(g, rect, id); continue; }

            if (id == "fill")
            {
                DrawFill(g, rect, active: Fill);
                continue;
            }

            var active = ItemSelected(id);

            FluentDrawing.ToolbarButton(g, rect, Scale, active, hovered, pressed);
            if (active)
            {
                var selected = Rectangle.Inflate(rect, -Px(2), -Px(2));
                using var indicator = new Pen(AppTheme.AdaptAccent(Accent), Math.Max(2, 2 * Scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(indicator, rect.Left + rect.Width / 2f - Px(5), selected.Bottom - Px(1), rect.Left + rect.Width / 2f + Px(5), selected.Bottom - Px(1));
            }

            DrawIcon(g, id, rect, active, hovered || pressed);
        }

        using var divider = new Pen(Divider, 1f);
        foreach (var d in _dividers)
            g.DrawLine(divider, d.X + 0.5f, d.Y, d.X + 0.5f, d.Bottom);
    }

    // -------------------------------------------------------------- options

    private void DrawSwatch(Graphics g, Rectangle rect, Color color, bool current, bool hovered, bool pressed)
    {
        var theme = AppTheme.Current;
        var radius = (current ? 5 : 3) * Scale;
        var selected = !current && color.ToArgb() == Color.ToArgb();
        if (selected || hovered || pressed)
        {
            var outline = selected ? theme.Muted : pressed ? theme.Accent : theme.Border;
            FluentDrawing.Surface(g, rect, radius + SwatchInset * Scale, null, outline);
        }

        rect.Inflate(-Px(SwatchInset), -Px(SwatchInset));
        var transparent = current && Tool == ToolKind.Marker;
        if (transparent)
        {
            DrawCheckerboard(g, rect, radius);
            color = Color.FromArgb((int)(255 * MarkerOpacity / 100d), color);
        }
        var needsEdge = theme.HighContrast || transparent || AppTheme.ContrastRatio(color, theme.Card) < 1.5;
        FluentDrawing.Surface(g, rect, radius, color, needsEdge ? theme.Border : null);

        if (current)
        {
            var indicator = new Rectangle(rect.Right - Px(18), rect.Bottom - Px(18), Px(16), Px(16));
            FluentDrawing.Surface(g, indicator, Px(4), theme.Card);
            FluentIcons.Draw(g, "palette", indicator, IconColor);
        }
    }

    private void DrawCheckerboard(Graphics g, Rectangle rect, float radius)
    {
        using var clip = FluentDrawing.Rounded(RectangleF.Inflate(rect, -.5f, -.5f), radius);
        using var gray = new SolidBrush(Color.FromArgb(210, 210, 210));
        var cell = Math.Max(2, Px(6));
        var state = g.Save();
        try
        {
            g.SetClip(clip, CombineMode.Intersect);
            g.FillRectangle(Brushes.White, rect);
            for (var y = 0; y < rect.Height; y += cell)
                for (var x = (y / cell % 2) * cell; x < rect.Width; x += 2 * cell)
                    g.FillRectangle(gray, rect.X + x, rect.Y + y, cell, cell);
        }
        finally { g.Restore(state); }
    }

    /// <summary>Fill style cell: hatch = outline only, solid square = filled.</summary>
    private void DrawFill(Graphics g, Rectangle rect, bool active)
    {
        var box = new Rectangle(
            rect.X + Px(8),
            rect.Y + Px(8),
            rect.Width - Px(16),
            rect.Height - Px(16));

        if (active)
        {
            using var brush = new SolidBrush(Color);
            g.FillRectangle(brush, box);
            return;
        }

        // diagonal hatch, clipped to the shape, like Snipaste's "no fill"
        var state = g.Save();
        g.SetClip(box);

        using (var pen = new Pen(IconColor, 1f))
        {
            for (var x = box.Left - box.Height; x < box.Right; x += Math.Max(2, Px(3)))
                g.DrawLine(pen, x, box.Bottom, x + box.Height, box.Top);
        }

        g.Restore(state);

        using var border = new Pen(IconColor, 1f);
        g.DrawRectangle(border, box);
    }

    private void DrawWidth(Graphics g, Rectangle rect)
    {
        var theme = AppTheme.Current;
        var content = FluentChooser.DrawField(g, rect, Scale, theme.Field, theme.Border);
        var width = Tool == ToolKind.Marker ? MarkerWidth : Tool is ToolKind.Eraser or ToolKind.Mosaic ? BrushWidth : StrokeWidth;
        var diameter = (int)Math.Clamp(width * 2.4f * Scale, 5f, 16f * Scale);
        var box = new Rectangle(content.X + (content.Width - diameter) / 2, content.Y + (content.Height - diameter) / 2, diameter, diameter);

        using (var brush = new SolidBrush(Color))
            g.FillEllipse(brush, box);

        using var ring = new Pen(Color.FromArgb(140, 0, 0, 0), 1f);
        g.DrawEllipse(ring, box);
    }

    private void DrawSlider(Graphics g, Rectangle rect, string id)
    {
        var fraction = id == "opacity" ? (MarkerOpacity - 5) / 95f : (MosaicBlock - 2) / 38f;
        var left = rect.Left + Px(8);
        var right = rect.Right - Px(40);
        var y = rect.Top + rect.Height / 2;
        using var track = new Pen(Color.FromArgb(190, 190, 190), Px(3));
        using var active = new Pen(Accent, Px(3));
        g.DrawLine(track, left, y, right, y);
        var x = left + (right - left) * fraction;
        g.DrawLine(active, left, y, x, y);
        using var fill = new SolidBrush(Color.White);
        g.FillRectangle(fill, x - Px(4), y - Px(6), Px(8), Px(12));
        g.DrawRectangle(active, x - Px(4), y - Px(6), Px(8), Px(12));
        using var font = new Font("Segoe UI", 11 * Scale, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, id == "opacity" ? $"{MarkerOpacity}%" : MosaicBlock.ToString(), font,
            new Rectangle(right + Px(5), rect.Y, Px(35), rect.Height), IconColor, TextFormatFlags.VerticalCenter);
    }

    // ---------------------------------------------------------------- icons

    private void DrawIcon(Graphics g, string id, Rectangle rect, bool active, bool highlighted)
    {
        var theme = AppTheme.Current;
        var color = id == "undo" && !CanUndo || id == "redo" && !CanRedo ? theme.Disabled :
            theme.HighContrast && (active || highlighted) ? theme.OnAccent : active ? AppTheme.AdaptAccent(Accent) : IconColor;

        FluentIcons.DrawToolbarIcon(g, id, rect, Scale, color);
    }
}
