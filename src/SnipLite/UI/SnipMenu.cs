using System.Drawing.Drawing2D;

namespace SnipLite;

/// <summary>
/// Theme-aware rounded menus shared by the tray, setting pickers and capture tools.
/// </summary>
internal sealed class SnipMenuRenderer : ToolStripProfessionalRenderer
{
    internal static Color Back => AppTheme.Current.Card;
    internal static Color Hover => AppTheme.Current.Hover;
    private static Color ItemInk(ToolStripItem? item, Color normal) =>
        item is { Enabled: false } ? AppTheme.Current.Disabled :
        AppTheme.Current.HighContrast && item is { Selected: true } ? AppTheme.Current.OnAccent : normal;

    public SnipMenuRenderer() : base(new SnipMenuColors())
    {
        RoundedEdges = false;
    }

    internal static float PopupRadius(Control popup) => 8 * popup.DeviceDpi / 96f;

    /// <summary>
    /// Render callbacks use item-local coordinates, even for rows below a separator.
    /// Fill the complete item so the highlight and its centered text share a row.
    /// </summary>
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var background = new SolidBrush(Back)) g.FillRectangle(background, new Rectangle(Point.Empty, e.Item.Size));
        if (e.Item.Selected && e.Item.Enabled)
            DrawHighlight(g, new Rectangle(Point.Empty, e.Item.Size), (e.ToolStrip?.DeviceDpi ?? 96) / 96f);
        if (e.Item is ToolStripMenuItem { Checked: false, Tag: Image image })
        {
            var size = 16 * (e.ToolStrip?.DeviceDpi ?? 96) / 96f;
            Plugins.PluginIcon.Draw(g, image, new RectangleF(8, (e.Item.Height - size) / 2, size, size), ItemInk(e.Item, AppTheme.Current.Text));
        }
        else if (e.Item is ToolStripMenuItem { Checked: false, Tag: string icon } && icon.StartsWith("fluent:", StringComparison.Ordinal))
        {
            var size = 16 * (e.ToolStrip?.DeviceDpi ?? 96) / 96f;
            FluentIcons.Draw(g, icon[7..], new RectangleF(8, (e.Item.Height - size) / 2, size, size), ItemInk(e.Item, AppTheme.Current.Text));
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = ItemInk(e.Item, AppTheme.Current.Text);
        e.TextRectangle = new Rectangle(e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height);
        e.TextFormat = (e.TextFormat & ~TextFormatFlags.Bottom) | TextFormatFlags.VerticalCenter;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var box = e.ImageRectangle;
        DrawTick(e.Graphics,
            box.Left + box.Width / 2,
            box.Top + box.Height / 2,
            Math.Max(4, box.Width / 3), ItemInk(e.Item, AppTheme.Current.HighContrast ? AppTheme.Current.Text : AppTheme.Current.Accent));
    }

    internal static void DrawHighlight(Graphics graphics, Rectangle row, float scale)
    {
        var previous = graphics.PixelOffsetMode;
        try
        {
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            FluentDrawing.Surface(graphics, Rectangle.Inflate(row, -2, -1), 5 * scale, Hover);
        }
        finally { graphics.PixelOffsetMode = previous; }
    }

    internal static void DrawTick(Graphics g, int x, int y, int arm, Color? color = null)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var pen = new Pen(color ?? AppTheme.Current.Accent, 1.6f);
        g.DrawLines(pen, new[]
        {
            new Point(x - arm, y),
            new Point(x - arm / 3, y + arm * 2 / 3),
            new Point(x + arm, y - arm)
        });
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(AppTheme.Current.Border, 1f);
        var y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        var bounds = new Rectangle(Point.Empty, e.ToolStrip.Size);
        var radius = PopupRadius(e.ToolStrip);
        FluentDrawing.Surface(e.Graphics, bounds, radius, fill: null, border: AppTheme.Current.Border);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = ItemInk(e.Item, AppTheme.Current.Text);
        base.OnRenderArrow(e);
    }

    private sealed class SnipMenuColors : ProfessionalColorTable
    {
        private static Color Border => AppTheme.Current.Border;

        public override Color ToolStripDropDownBackground => Back;
        public override Color ImageMarginGradientBegin => Back;
        public override Color ImageMarginGradientMiddle => Back;
        public override Color ImageMarginGradientEnd => Back;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Hover;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color MenuItemPressedGradientBegin => Hover;
        public override Color MenuItemPressedGradientMiddle => Hover;
        public override Color MenuItemPressedGradientEnd => Hover;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Back;
        public override Color ButtonSelectedHighlight => Hover;
        public override Color ButtonSelectedHighlightBorder => Border;
    }
}

internal static class SnipMenu
{
    // The menu owns the supplied font, including the default font allocated here.
    public static ContextMenuStrip Create(Font? font = null) => Configure(new ContextMenuStrip(), font);

    internal static T Configure<T>(T menu, Font? font = null) where T : ContextMenuStrip
    {
        var ownedFont = font ?? new Font("Microsoft YaHei UI", 9f);
        menu.Font = ownedFont;
        menu.Disposed += (_, _) => ownedFont.Dispose();
        ConfigurePopup(menu);
        return menu;
    }

    // WinForms gives each submenu a separate window, even when it inherits the renderer.
    internal class MenuItem(string text) : ToolStripMenuItem(text)
    {
        protected override ToolStripDropDown CreateDefaultDropDown()
        {
            var popup = base.CreateDefaultDropDown();
            if (popup is ToolStripDropDownMenu menu) ConfigurePopup(menu);
            return popup;
        }
    }

    private static void ConfigurePopup(ToolStripDropDownMenu menu)
    {
        menu.BackColor = SnipMenuRenderer.Back;
        menu.ForeColor = AppTheme.Current.Text;
        menu.ShowImageMargin = false;
        menu.ShowCheckMargin = true;
        menu.DropShadowEnabled = false;
        menu.Renderer = new SnipMenuRenderer();
        menu.Padding = new Padding(4);
        // An explicit HRGN would override the compositor's antialiased corners.
        var nativeCorners = false;
        void UpdateCorners()
        {
            if (!nativeCorners) FluentDrawing.ClipToRoundedBounds(menu, SnipMenuRenderer.PopupRadius(menu));
        }
        menu.HandleCreated += (_, _) =>
        {
            menu.Region = null;
            nativeCorners = AppTheme.TryRoundWindow(menu);
            UpdateCorners();
        };
        menu.SizeChanged += (_, _) => { if (menu.IsHandleCreated) UpdateCorners(); };
        void ApplyTheme() { if (!menu.IsDisposed) { menu.BackColor = SnipMenuRenderer.Back; menu.ForeColor = AppTheme.Current.Text; menu.Invalidate(true); } }
        AppTheme.Changed += ApplyTheme;
        menu.Disposed += (_, _) => AppTheme.Changed -= ApplyTheme;
        menu.Opening += (_, _) => { ApplyTheme(); UiText.Apply(menu); };
    }

    public static void DisposeAfterClose(ContextMenuStrip menu)
    {
        if (menu.IsDisposed) return;
        if (menu.Visible) menu.Close();
        if (SynchronizationContext.Current is WindowsFormsSynchronizationContext context)
            context.Post(_ => menu.Dispose(), null);
        else menu.Dispose();
    }

    public static ToolStripMenuItem Item(string text, Action? action = null, string shortcut = "", bool check = false, Image? pluginIcon = null, string? iconId = null)
    {
        iconId ??= FluentIcons.ForLabel(text);
        var item = new MenuItem(text)
        {
            CheckOnClick = false,
            Checked = check,
            TextAlign = ContentAlignment.MiddleLeft,
            Tag = (object?)pluginIcon ?? (string.IsNullOrEmpty(iconId) ? null : "fluent:" + iconId),
            Padding = new Padding(0, 5, 0, 5)
        };

        if (shortcut.Length > 0)
            item.ShortcutKeyDisplayString = shortcut;

        if (action is not null) item.Click += (_, _) => action();
        Localization.LocalizedControls.Apply(item);
        return item;
    }
}
