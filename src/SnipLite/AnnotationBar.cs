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
        ("rect", "矩形（R）"), ("ellipse", "椭圆（E）"), ("arrow", "箭头（A）"), ("step", "步骤（N）"),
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
    internal bool EditingPin { get; set; }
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
    internal string DisplayStatus => Status is { Length: > 0 } message ? message : MarkingText ? TextMarker.Status : "";
    private string StatusLine => DisplayStatus.Replace('\r', ' ').Replace('\n', ' ');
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

    public ToolKind Tool
    {
        get;
        set
        {
            if (value == ToolKind.Marker && field != value) MarkerMode = MarkerMode.Text;
            field = value;
        }
    } = ToolKind.None;
    public Color Color { get; set; } = Palette[3];
    public float StrokeWidth { get; set; } = 3f;
    public string FontFamily { get; set; } = "Microsoft YaHei UI";
    public float FontSize { get; set; } = 16f;
    public ArrowStyle ArrowStyle { get; set; }
    public float MarkerWidth { get; set; } = 24;
    public float BrushWidth { get; set; } = 28;
    public int MarkerOpacity { get; set; } = 50;
    public int MosaicBlock { get; set; } = 12;
    internal MarkerMode MarkerMode { get; set; }
    internal TextMarkerSession TextMarker { get; } = new();
    internal bool MarkingText => Tool == ToolKind.Marker && MarkerMode == MarkerMode.Text && !OcrMode;

    internal void SetAreaMode(string id)
    {
        var rectangle = id == "moderect";
        if (Tool == ToolKind.Marker)
            MarkerMode = id == "modetext" ? MarkerMode.Text : rectangle ? MarkerMode.Rectangle : MarkerMode.Brush;
        else if (Tool == ToolKind.Mosaic) MosaicRectangle = rectangle;
        else if (Tool == ToolKind.Eraser) EraserRectangle = rectangle;
    }

    public bool MosaicRectangle { get; set; } = true;
    public bool EraserRectangle { get; set; }
    public bool RectangleMode => Tool switch
    {
        ToolKind.Marker => MarkerMode == MarkerMode.Rectangle,
        ToolKind.Mosaic => MosaicRectangle,
        ToolKind.Eraser => EraserRectangle,
        _ => false
    };

    /// <summary>Theme colour: the active-tool band and the bar border.</summary>
    public Color Accent { get; set; } = DefaultAccent;

    /// <summary>Shapes are outlines by default; the second cell of row 2 fills them.</summary>
    internal StepStyle StepStyle { get; set; }
    internal StepSequence StepSequence { get; set; }
    internal StepNumbering Steps { get; } = new();
    internal StepNumberEditor? NumberEditor { get; set; }
    internal AnnotationSizePreview SizePreview { get; } = new();
    private float _stepDiameter = 30;
    private bool _stepFill = true, _shapeFill;
    public bool Fill
    {
        get => Tool == ToolKind.Step ? _stepFill : _shapeFill;
        set { if (Tool == ToolKind.Step) _stepFill = value; else _shapeFill = value; }
    }

    internal Color StepPreviewColor(Color background)
    {
        if (AppTheme.Current.HighContrast)
            return background == AppTheme.Current.Hover ? AppTheme.Current.OnAccent : AppTheme.Current.Text;
        if (AppTheme.ContrastRatio(Color, background) >= 3) return Color;
        var adjusted = AppTheme.AdaptAccent(Color);
        return AppTheme.ContrastRatio(adjusted, background) >= 3 ? adjusted : AppTheme.Current.Text;
    }

    internal void LoadStep(StepShape step, float scale)
    {
        StepStyle = step.Style;
        StepSequence = step.Sequence;
        _stepDiameter = step.Width / scale;
    }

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
    internal int RowGap => Px(FluentChooser.Gap);
    internal int DockedCommandHeight { get; set; }
    internal FluentChooser.Anchor PopupAnchor(string id)
    {
        var button = ItemBounds(id);
        var left = button.Left == OptionsBounds.Left + Px(Pad) ? OptionsBounds.Left : button.Left;
        var top = Bounds.Top - (DockedOptions ? DockedCommandHeight : 0);
        var bottom = Bounds.Bottom;
        if (AttachedPanelHeight > 0)
        {
            top = Math.Min(top, AttachedPanelTop);
            bottom = Math.Max(bottom, AttachedPanelTop + AttachedPanelHeight);
        }
        return new(Rectangle.FromLTRB(left, top, left + button.Width, bottom), RowGap, _expandUp);
    }
    private bool _expandUp;
    internal int AttachedPanelTop => _expandUp ? Bounds.Top - RowGap - AttachedPanelHeight : Bounds.Bottom + RowGap;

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
        (CaptureAction.Pin, "finish") when EditingPin => UiText.T("完成编辑，更新原贴图"),
        (CaptureAction.Pin, "pin") when !EditingPin => UiText.T("贴图"),
        (CaptureAction.QuickSave, "quicksave") => UiText.T("快速保存"),
        _ => null
    };

    internal static int ButtonGroup(string id) => id switch
    {
        "rect" or "ellipse" or "step" or "arrow" or "pen" or "marker" or "mosaic" or "text" or "eraser" => 0,
        "undo" or "redo" => 1,
        "ocr" or "translate" or "qr" => 2,
        "close" or "pin" or "save" or "copy" or "quicksave" or "finish" => 4,
        _ => 3
    };

    internal const int MaxStrokeWidth = 100;
    internal int MinimumWidth => Tool == ToolKind.Step ? 12 : 1;

    internal float ActiveWidth
    {
        get => Tool switch
        {
            ToolKind.Step => _stepDiameter,
            ToolKind.Marker => MarkerWidth,
            ToolKind.Mosaic or ToolKind.Eraser => BrushWidth,
            _ => StrokeWidth
        };
        set
        {
            if (Tool == ToolKind.Step) _stepDiameter = Math.Max(MinimumWidth, value);
            else if (Tool == ToolKind.Marker) MarkerWidth = value;
            else if (Tool is ToolKind.Mosaic or ToolKind.Eraser) BrushWidth = value;
            else StrokeWidth = value;
        }
    }

    internal Shape StartShape(Point start, float pixelScale)
    {
        var shape = Shape.Create(Tool, start, Color, ActiveWidth * pixelScale);
        shape.Fill = Fill;
        if (shape is StepShape step)
        {
            step.ApplyStyle(this);
            Steps.Preview(step);
        }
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
        Bounds = DragHandle = Rectangle.Empty;
        ManualLocation = null;
        _main = Rectangle.Empty;
        _options = Rectangle.Empty;
    }

    internal bool DockedOptions { get; init; }
    internal bool AllowDrag { get; init; }
    internal Rectangle DragHandle { get; private set; }
    internal Point? ManualLocation { get; set; }
    private Rectangle _moveLimits;

    internal Point ClampLocation(Point p) => new(
        Math.Clamp(p.X, _moveLimits.Left, _moveLimits.Right),
        Math.Clamp(p.Y, _moveLimits.Top, _moveLimits.Bottom));
    internal bool HandleHovered { get; set; }
    internal bool HandlePressed { get; set; }

    public void Layout(Rectangle selection, Size screen, Point origin = default)
    {
        selection.Offset(-origin.X, -origin.Y);
        LayoutRows(selection, screen, origin, forceHandle: false);
        NumberEditor?.AlignToField();
    }

    private void LayoutRows(Rectangle selection, Size screen, Point origin, bool forceHandle)
    {
        _items.Clear();
        _dividers.Clear();

        var button = Px(RowButtonSize);
        var gap = Px(Gap);
        var rowGap = RowGap;
        using var actionFont = CreateInterfaceFont();
        var showsPalette = !OcrMode && Tool is not (ToolKind.None or ToolKind.Eraser or ToolKind.Mosaic);
        var rowHeight = Math.Max(Px(SecondaryRowHeight), (int)Math.Ceiling(actionFont.Size * 1.4f) + Px(10));
        var pad = Px(Pad);
        var group = Px(Group);
        var rowLimit = DockedOptions ? screen.Width : Math.Max(button + 2 * pad, screen.Width - Px(4));

        var showOptions = !OcrMode && Tool != ToolKind.None;

        // ---------------------------------------------------------- row 1
        // Keep the grip stable when a large selection may need to be annotated behind the bar.
        _expandUp = false;
        var outside = Math.Max(selection.Top, screen.Height - selection.Bottom) - Px(10) - 2;
        var movable = AllowDrag && !DockedOptions;
        var withHandle = movable && (EditingPin || forceHandle || outside < button + 2 * pad + 2 * (rowHeight + rowGap));
        DragHandle = withHandle ? new Rectangle(pad, pad, Px(22), button) : Rectangle.Empty;
        var x = withHandle ? DragHandle.Right + gap : pad;
        var y = pad;

        void Add(int left, int top, int width, int height, string id)
            => _items.Add((new Rectangle(left, top, width, height), id));

        var previousGroup = -1;
        var commands = DockedOptions ? Enumerable.Empty<string>() : OrderedButtons();
        if (!DockedOptions && EnterAction == CaptureAction.QuickSave) commands = commands.Append("quicksave");
        if (EditingPin) commands = commands.Where(id => id != "copy").Append("copy").Append("finish");
        foreach (var id in commands)
        {
            // F1 visibility is independent of the opt-in list for image plugins.
            if (HiddenButtons.Contains(id) && !(EditingPin && (id == "finish" || id.Contains('/')))) continue;
            var currentGroup = ButtonGroup(id);
            var dividerSpace = previousGroup >= 0 && previousGroup != currentGroup ? group * 2 - gap : 0;
            if (EditingPin && id == "copy" && x > pad && x + dividerSpace + 2 * button + gap + pad > rowLimit)
            {
                x = pad;
                y += button + gap;
                previousGroup = -1;
            }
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

            if (Tool == ToolKind.Step)
            {
                Option("stepstyle", 54);
                Option("stepsequence", 84);
                if (StepSequence != StepSequence.None) Option("stepstart", 62);
                Option("stepsize", 72);
            }
            if (!ShowsTextStyle && Tool != ToolKind.Step && !MarkingText) Option("width", 48);
            if (Tool is ToolKind.Marker or ToolKind.Mosaic or ToolKind.Eraser)
            {
                Option("modebrush");
                Option("moderect");
                if (Tool == ToolKind.Marker) Option("modetext");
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
        if (movable && !withHandle && outside < placementHeight)
        {
            LayoutRows(selection, screen, origin, forceHandle: true);
            return;
        }
        if (!withHandle || mainHeight == 0)
        {
            DragHandle = Rectangle.Empty;
            ManualLocation = null;
        }

        // Anchor the main row at the selection edge. Only visible rows occupy space.
        var inset = Px(10);
        var below = screen.Height - selection.Bottom - inset - 2;
        var above = selection.Top - inset - 2;
        var inside = outside < mainHeight;
        var anchorAbove = above > below;
        var mainTop = inside ? screen.Height - inset - mainHeight
            : anchorAbove ? selection.Top - inset - mainHeight : selection.Bottom + inset;
        left = Math.Clamp(left, 2, Math.Max(2, screen.Width - mainWidth - 2));
        var optionsLeft = Math.Clamp(left, 2, Math.Max(2, screen.Width - _options.Width - 2));
        left += origin.X;
        optionsLeft += origin.X;
        if (!DragHandle.IsEmpty)
        {
            _moveLimits = new Rectangle(origin.X + 2, origin.Y + 2,
                Math.Max(0, screen.Width - Math.Max(mainWidth, _options.Width) - 4),
                Math.Max(0, screen.Height - mainHeight - 4));
            if (ManualLocation is Point position)
            {
                var clamped = ClampLocation(position);
                left = optionsLeft = clamped.X;
                mainTop = clamped.Y - origin.Y;
                anchorAbove = false;
            }
        }

        // When only the main row fits outside, flip the expansion instead of moving the anchor.
        var extra = placementHeight - mainHeight;
        var roomUp = mainTop - 2;
        var roomDown = screen.Height - mainTop - mainHeight - 2;
        _expandUp = anchorAbove ? roomUp >= extra || roomUp > roomDown
            : roomDown < extra && roomUp > roomDown;
        var stackTop = Math.Clamp(mainTop - (_expandUp ? extra : 0), 2, Math.Max(2, screen.Height - placementHeight - 2));
        var topPos = origin.Y + stackTop + (_expandUp ? placementHeight - totalHeight : 0);
        Bounds = Rectangle.FromLTRB(Math.Min(left, optionsLeft), topPos,
            Math.Max(left + Math.Max(mainWidth, _message.Width), optionsLeft + _options.Width), topPos + totalHeight);

        // Reverse the order of whole blocks, keeping wrapped rows and their hit targets together.
        var options = _options;
        var message = _message;
        Rectangle Place(Rectangle rect)
        {
            var block = options.Contains(rect) ? options : message.Contains(rect) ? message : _main;
            var dy = _expandUp ? totalHeight - block.Bottom - block.Top : 0;
            rect.Offset(block == options ? optionsLeft : left, topPos + dy);
            return rect;
        }
        for (var i = 0; i < _items.Count; i++)
        {
            var (rect, id) = _items[i];
            _items[i] = (Place(rect), id);
        }
        for (var i = 0; i < _dividers.Count; i++)
            _dividers[i] = Place(_dividers[i]);
        if (!DragHandle.IsEmpty) DragHandle = Place(DragHandle);
        if (!_options.IsEmpty) _options = Place(_options);
        if (!_message.IsEmpty) _message = Place(_message);
        _main = Place(_main);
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

    internal static string? PlainToolLabel(string? id) => id switch
    {
        "rect" => "矩形", "ellipse" => "椭圆", "arrow" => "箭头", "step" => "步骤",
        "pen" => "铅笔", "marker" => "马克笔", "mosaic" => "马赛克", "text" => "文字",
        "eraser" => "橡皮擦，仅擦除标注", "undo" => "撤销", "redo" => "重做",
        _ => null
    };

    public static string Hint(string? id, bool ocrMode, bool showShortcuts = true)
    {
        if (!showShortcuts && PlainToolLabel(id) is { } label) return UiText.T(label);
        return CommandHint(id, ocrMode, showShortcuts);
    }

    private static string CommandHint(string? id, bool ocrMode, bool showShortcuts) => id switch
    {
        "undo" => UiText.T("撤销（Ctrl+Z）"),
        "redo" => UiText.T("重做（Ctrl+Y）"),
        "fill" => UiText.T("实心 / 空心"),
        "ocr" => ocrMode ? UiText.T(showShortcuts ? "退出文字选择（Esc）" : "退出文字选择") : UiText.T("识别文字（OCR）"),
        "qr" => UiText.T("识别二维码 / 条码"),
        "translate" => UiText.T("截图翻译（默认英语 → 中文）"),
        "finish" => UiText.T("完成编辑，更新原贴图"),
        "copy" => UiText.T(ocrMode || !showShortcuts ? "复制截图" : "复制截图（Ctrl+C）"),
        "close" => UiText.T(ocrMode || !showShortcuts ? "取消截图" : "取消截图（Esc）"),
        "pin" => UiText.T(showShortcuts ? "贴图（Ctrl+T）" : "贴图"),
        "save" => UiText.T(showShortcuts ? "另存为（Ctrl+S）" : "另存为…"),
        "step" => UiText.T("步骤（N）"), "stepstyle" => UiText.T("外形与填充"), "stepsequence" => UiText.T("序号样式"), "stepsize" => UiText.T("步骤大小"), "stepstart" => UiText.T("序号（滚动调整）"),
        "rect" => UiText.T("矩形（R）"), "ellipse" => UiText.T("椭圆（E）"), "arrow" => UiText.T("箭头（A）"),
        "pen" => UiText.T("铅笔（P）"), "marker" => UiText.T("马克笔（H）"), "text" => UiText.T("文字（T）"),
        "mosaic" => UiText.T("马赛克（M）"), "eraser" => UiText.T("橡皮擦（X），仅擦除标注"),
        "fontfamily" => UiText.T("选择字体"), "fontsize" => UiText.T("设置字号（可输入数值）"),
        "colorcur" => UiText.T("选择颜色"), "width" => UiText.T("设置线宽 / 笔刷大小"),
        "modetext" => UiText.T("划词"),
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
            "step" => Tool == ToolKind.Step,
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
            "modetext" => MarkingText,
            "modebrush" or "modeline" => !RectangleMode && !MarkingText,
            _ => false
        };
    }

    public void Render(Graphics g, float mainProgress = 1, float optionsProgress = 1)
    {
        if (_items.Count == 0 && _message.Height == 0) return;
        if (DockedOptions) FluentDrawing.DockedRow(g, Bounds);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (_main.Height > 0) FluentDrawing.Toolbar(g, _main, Scale, mainProgress);

        if (!DragHandle.IsEmpty)
        {
            FluentDrawing.ToolbarButton(g, DragHandle, Scale, false, HandleHovered, HandlePressed);
            using var dots = new SolidBrush(HandlePressed ? AppTheme.Current.Accent : AppTheme.Current.Muted);
            var cx = DragHandle.Left + DragHandle.Width / 2f;
            var cy = DragHandle.Top + DragHandle.Height / 2f;
            var radius = 1.35f * Scale;
            for (var i = -1; i <= 1; i++)
            for (var j = -1; j <= 1; j += 2)
                g.FillEllipse(dots, cx + j * 2.6f * Scale - radius, cy + i * 5.2f * Scale - radius, radius * 2, radius * 2);
        }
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
            if (id == "stepstart")
            {
                DrawStepNumber(g, rect, hovered, pressed);
                continue;
            }
            if (id is "fontfamily" or "fontsize" or "arrowstyle" or "stepstyle" or "stepsequence" or "stepsize")
            {
                var theme = AppTheme.Current;
                var surface = FluentDrawing.ButtonSurface(theme.Field, false, hovered, pressed);
                var ink = theme.HighContrast && surface == theme.Hover ? theme.OnAccent : theme.Text;
                if (id == "stepsize")
                {
                    FluentDrawing.Surface(g, rect, Px(5), surface, theme.Border);
                    using var sizeFont = new Font("Segoe UI", 12 * Scale, GraphicsUnit.Pixel);
                    TextRenderer.DrawText(g, $"{ActiveWidth:0} px", sizeFont, rect, ink,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding
                        | TextFormatFlags.PreserveGraphicsTranslateTransform);
                    continue;
                }
                var textRect = FluentChooser.DrawField(g, rect, Scale, surface, theme.Border);
                if (id == "stepstyle")
                {
                    var sample = new StepShape { Style = StepStyle, Fill = Fill, Number = 1, Sequence = StepSequence,
                        Color = StepPreviewColor(surface), Width = Px(21), Center = new Point(textRect.Left + textRect.Width / 2, textRect.Top + textRect.Height / 2) };
                    sample.Draw(g);
                }
                else if (id == "arrowstyle")
                {
                    var arrow = new ArrowShape { Start = new Point(textRect.Left + Px(2), textRect.Top + textRect.Height / 2), End = new Point(textRect.Right - Px(2), textRect.Top + textRect.Height / 2), Width = 1.6f * Scale, Color = ink, Style = ArrowStyle };
                    using var dummy = new Bitmap(1, 1); arrow.Render(g, dummy);
                }
                else
                {
                    using var font = new Font("Microsoft YaHei UI", 12 * Scale, GraphicsUnit.Pixel);
                    var label = id switch
                    {
                        "stepsequence" => AnnotationOptions.SequenceSample(StepSequence),
                        "fontfamily" => FontFamily,
                        _ => FontSize.ToString("0.#")
                    };
                    TextRenderer.DrawText(g, label, font, textRect, ink,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                        | TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.NoPadding
                        | (id == "stepsequence" ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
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
                using var indicator = new Pen(AppTheme.SelectedIcon(Accent), Math.Max(2, 2 * Scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(indicator, rect.Left + rect.Width / 2f - Px(5), selected.Bottom - Px(1), rect.Left + rect.Width / 2f + Px(5), selected.Bottom - Px(1));
            }

            DrawIcon(g, id, rect, active, hovered || pressed);
        }

        using var divider = new Pen(Divider, 1f);
        foreach (var d in _dividers)
            g.DrawLine(divider, d.X + 0.5f, d.Y, d.X + 0.5f, d.Bottom);
    }

    // -------------------------------------------------------------- options

    private void DrawStepNumber(Graphics g, Rectangle rect, bool hovered, bool pressed)
    {
        var theme = AppTheme.Current;
        var editing = NumberEditor?.Editing == true;
        var highlight = !editing && (hovered || pressed);
        var ink = theme.HighContrast && highlight ? theme.OnAccent : theme.Text;
        if (editing || highlight)
            FluentDrawing.Surface(g, rect, Px(5), editing ? theme.Field :
                theme.HighContrast ? theme.Hover : FluentDrawing.ButtonSurface(theme.Field, false, hovered, pressed));
        var icon = new Rectangle(rect.Left + Px(4), rect.Top, Px(22), rect.Height);
        FluentIcons.DrawToolbarIcon(g, "hash", icon, .8f * Scale, ink);
        if (editing)
        {
            using var line = new Pen(theme.HighContrast ? theme.Text : AppTheme.SelectedIcon(Accent), Math.Max(2, 2 * Scale))
                { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(line, rect.Left + Px(4), rect.Bottom - Px(2), rect.Right - Px(4), rect.Bottom - Px(2));
            return;
        }
        using var font = new Font("Segoe UI", 14 * Scale, GraphicsUnit.Pixel);
        var value = NumberEditor?.Value ?? Steps.Next;
        TextRenderer.DrawText(g, value.ToString(), font, StepNumberEditor.Digits(rect, Scale), ink,
            TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            | TextFormatFlags.PreserveGraphicsTranslateTransform);
    }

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
            if (AppTheme.ContrastRatio(Color, AppTheme.Current.Card) < 3)
            {
                using var edge = new Pen(AppTheme.Current.Muted, Math.Max(1, Scale));
                g.DrawRectangle(edge, box);
            }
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
        var width = ActiveWidth;
        var diameter = (int)Math.Clamp(width * 2.4f * Scale, 5f, 16f * Scale);
        var box = new Rectangle(content.X + (content.Width - diameter) / 2, content.Y + (content.Height - diameter) / 2, diameter, diameter);

        using (var brush = new SolidBrush(Color))
            g.FillEllipse(brush, box);

        using var ring = new Pen(AppTheme.ContrastRatio(Color, theme.Field) < 3 ? theme.Muted : theme.Border, Math.Max(1, Scale));
        g.DrawEllipse(ring, box);
    }

    private void DrawSlider(Graphics g, Rectangle rect, string id)
    {
        var fraction = id == "opacity" ? (MarkerOpacity - 5) / 95f : (MosaicBlock - 2) / 38f;
        var left = rect.Left + Px(8);
        var right = rect.Right - Px(40);
        var y = rect.Top + rect.Height / 2;
        var theme = AppTheme.Current;
        using var track = new Pen(theme.Muted, Px(3));
        using var active = new Pen(theme.HighContrast ? theme.Text : AppTheme.SelectedIcon(Accent), Px(3));
        g.DrawLine(track, left, y, right, y);
        var x = left + (right - left) * fraction;
        g.DrawLine(active, left, y, x, y);
        using var fill = new SolidBrush(theme.Field);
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
            theme.HighContrast && (active || highlighted) ? theme.OnAccent : active || id == "finish" ? AppTheme.SelectedIcon(Accent) : IconColor;

        FluentIcons.DrawToolbarIcon(g, id, rect, Scale, color);
    }
}
