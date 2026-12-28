using System.Drawing.Drawing2D;
using SnipLite.Plugins;

namespace SnipLite;

internal sealed class TrayMenu(AppSettings settings, PluginManager plugins, Action<string> run) : ContextMenuStrip
{
    private (bool Through, int Dpi, Size Area)? _layout;

    internal void ShowAt(Point anchor)
    {
        // Use the original click even if the pointer moved while the worker was waking.
        var work = Screen.FromPoint(anchor).WorkingArea;
        // Move the hidden popup to the target monitor before measuring at its DPI.
        if (!Visible)
        {
            Location = anchor;
            _ = Handle;
        }
        var state = (Through: PinForm.HasMouseThrough, Dpi: DeviceDpi, Area: work.Size);
        if (_layout != state)
        {
            SuspendLayout();
            try
            {
                while (Items.Count > 0) Items[0].Dispose();
                Populate(this, settings, plugins, run, state.Through, state.Area);
                _layout = state;
            }
            finally { ResumeLayout(true); }
        }
        if (Items["keys"] is ToolStripMenuItem toggle) toggle.Checked = settings.HotkeysEnabled;
        Opacity = UiTransition.Enabled ? .86 : 1;
        // WinForms reuses the Show coordinates after Opening, so measure first.
        Show(PopupLocation(anchor, Size, work, DeviceDpi));
    }

    internal static Point PopupLocation(Point anchor, Size size, Rectangle work, int dpi)
    {
        int gap = Math.Max(1, (int)Math.Round(6 * dpi / 96f));
        int x = anchor.X - size.Width / 2;
        int above = anchor.Y - work.Top;
        int below = work.Bottom - anchor.Y;
        int y = above >= size.Height + gap || above >= below
            ? anchor.Y - gap - size.Height
            : anchor.Y + gap;
        return new Point(Math.Clamp(x, work.Left, Math.Max(work.Left, work.Right - size.Width)),
            Math.Clamp(y, work.Top, Math.Max(work.Top, work.Bottom - size.Height)));
    }

    internal static TrayMenu Create(AppSettings settings, PluginManager plugins, Action<string> run)
    {
        var menu = SnipMenu.Configure(new TrayMenu(settings, plugins, run), settings.CreateInterfaceFont());
        menu.ShowCheckMargin = false;
        menu.ShowItemToolTips = true;
        menu.LayoutStyle = ToolStripLayoutStyle.Flow;
        menu.AutoSize = false;
        if (menu.LayoutSettings is FlowLayoutSettings flow)
        {
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.WrapContents = true;
        }
        var fade = new UiTransition();
        menu.Disposed += (_, _) => fade.Dispose();
        menu.Opened += (_, _) => fade.Start(120, t => menu.Opacity = .86 + .14 * t);
        menu.Closed += (_, _) => fade.Stop();
        return menu;
    }

    private static void Populate(ContextMenuStrip menu, AppSettings settings, PluginManager plugins,
        Action<string> run, bool through, Size work)
    {
        int Px(int value) => (int)Math.Round(value * menu.DeviceDpi / 96f);
        string Shortcut(TrayCommand command) => settings.Hints.Tray && command.Key != Keys.None
            ? HotkeyDefinitions.Format(command.Key) : "";
        var commands = TrayCommand.All(settings, plugins)
            .Where(c => c.Visible(settings) && (c.Id != "mouse" || through)).ToArray();
        var groups = commands.ToLookup(c => c.Group);
        // A native drop-down reserves a left gutter even with ShowCheckMargin disabled.
        var pad = Math.Max(10, Px(7));
        menu.Padding = Padding.Empty;
        var width = Math.Min(work.Width - 2 * pad, Px(300));
        var height = Math.Max(Px(40), menu.Font.Height + Px(14));
        var small = Px(38);
        var gap = Px(12);
        var rows = new List<List<Entry>>();
        void Row(params Entry[] items) => rows.Add([..items]);
        void Break()
        {
            if (rows.Count > 0 && rows[^1].Count > 0) rows.Add([]);
        }
        Entry Make(TrayCommand c, bool compact = false)
        {
            var item = new Entry(c, compact) { ShortcutKeyDisplayString = Shortcut(c) };
            item.Click += (_, _) => run(c.Id);
            return item;
        }
        Entry Expand(string title, string icon, IEnumerable<TrayCommand> children, bool compact)
        {
            var item = new Entry(new TrayCommand(icon, title, icon, TrayGroup.More), compact);
            foreach (var child in children)
            {
                var sub = SnipMenu.Item(child.Title, () => run(child.Id), Shortcut(child), pluginIcon: child.Artwork, iconId: child.Icon);
                sub.Name = child.Id;
                sub.Padding = new Padding(0, Px(7), 0, Px(7));
                item.DropDownItems.Add(sub);
            }
            return item;
        }
        void Split(string id, TrayGroup group, string label, string icon)
        {
            var main = commands.FirstOrDefault(c => c.Id == id);
            var children = groups[group];
            if (!children.Any()) { if (main != null) Row(Make(main)); return; }
            var arrow = Expand(label, icon, children, main != null);
            if (main != null) Row(Make(main), arrow);
            else Row(arrow);
        }
        Split("capture", TrayGroup.Capture, "截屏选项", "crop");
        Split("pin", TrayGroup.Pins, "贴图管理", "group");
        foreach (var c in groups[TrayGroup.Main].Where(c => c.Id == "history")) Row(Make(c));

        Break();
        var pluginCommands = groups[TrayGroup.Plugins].ToArray();
        if (pluginCommands.Length > 3)
        {
            foreach (var plugin in pluginCommands.Take(2)) Row(Make(plugin));
            Row(Expand("插件", "plugin", pluginCommands.Skip(2), false));
        }
        else foreach (var plugin in pluginCommands) Row(Make(plugin));
        Break();
        foreach (var c in groups[TrayGroup.Recognition]) Row(Make(c));
        Break();
        if (commands.FirstOrDefault(c => c.Id == "keys") is { } keys) Row(Make(keys));
        Break();
        var footer = new List<Entry> { Make(new("preferences", "首选项", "gear", TrayGroup.System)) };
        if (commands.FirstOrDefault(c => c.Id == "plugins") is { } manage) footer.Add(Make(manage));
        if (groups[TrayGroup.More].Any()) footer.Add(Expand("更多操作", "more", groups[TrayGroup.More], true));
        footer.Add(Make(new("exit", "退出", "power", TrayGroup.System), compact: true));
        Row(footer.ToArray());

        // The secondary hit areas and footer are native menu items, including keyboard navigation.
        var separators = rows.Count(row => row.Count == 0);
        height = Math.Min(height, (work.Height - 2 * pad - separators * gap - 4) / (rows.Count - separators));
        int TextWidth(string? text) => string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, menu.Font).Width;
        foreach (var row in rows.Where(r => r.Count > 0))
        {
            var needed = row.Sum(item => item.Compact ? small : Px(58) + TextWidth(item.Text)
                + TextWidth(item.ShortcutKeyDisplayString) + (item.Name == "keys" ? Px(46) : item.HasDropDownItems ? Px(18) : 0));
            width = Math.Max(width, Math.Min(needed, Math.Min(Px(440), work.Width - pad * 2)));
        }
        var total = 0;
        foreach (var row in rows)
        {
            if (row.Count == 0)
            {
                menu.Items.Add(new ToolStripSeparator { AutoSize = false, Size = new Size(width, gap), Margin = new Padding(pad, 0, 0, 0) });
                total += gap;
                continue;
            }
            var space = width - small * row.Count(item => item.Compact);
            var wide = row.Where(item => !item.Compact).ToArray();
            var first = wide.Length == 1 ? space :
                Math.Clamp((space + TextWidth(wide[0].Text) - TextWidth(wide[1].Text)) / 2, space / 3, 2 * space / 3);
            foreach (var item in row)
            {
                var w = item.Compact ? small : item == wide[0] ? first : space - first;
                item.Margin = new Padding(item == row[0] ? pad : 0, row == rows[0] ? pad - 2 : 0, 0, 0);
                item.Size = new Size(w, height);
                menu.Items.Add(item);
            }
            total += height;
        }
        menu.Size = new Size(width + 2 * pad, total + 2 * pad);
    }

    private sealed class Entry : SnipMenu.MenuItem
    {
        private readonly TrayCommand _command;
        private readonly UiTransition _motion = new();
        private float _hover;
        internal bool Compact { get; }

        internal Entry(TrayCommand command, bool compact = false) : base(UiText.T(command.Title))
        {
            _command = command;
            Compact = compact;
            Name = command.Id;
            AccessibleName = Text;
            AutoSize = false;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            if (compact) ToolTipText = Text;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Animate(1); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Animate(0); }
        private void Animate(float target)
        {
            var start = _hover;
            _motion.Start(110, t => { _hover = start + (target - start) * t; Invalidate(); });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _motion.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var p = AppTheme.Current;
            var scale = (Owner?.DeviceDpi ?? 96) / 96f;
            int Px(int n) => (int)Math.Round(n * scale);
            var rect = new Rectangle(Point.Empty, Size);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var progress = Selected && Owner is { } owner && !Bounds.Contains(owner.PointToClient(Cursor.Position)) ? 1 : _hover;
            if (Pressed || progress > 0)
                FluentDrawing.Surface(g, Rectangle.Inflate(rect, -1, -1), 6 * scale,
                    Pressed ? p.AccentSoft : Color.FromArgb((int)(255 * progress), p.Hover));
            var ink = p.HighContrast ? (Pressed || progress > .5 ? p.OnAccent : p.Text)
                : Name == "exit" && Selected ? p.ErrorText : p.Text;
            var center = new Point(Width / 2, Height / 2);
            if (Compact)
            {
                using var pen = new Pen(p.Border, 1);
                g.DrawLine(pen, 0, center.Y - Px(8), 0, center.Y + Px(8));
                if (Name == "more")
                {
                    using var dots = new SolidBrush(ink);
                    for (var i = -1; i <= 1; i++)
                        g.FillEllipse(dots, center.X + i * Px(5) - scale, center.Y - scale, 2 * scale, 2 * scale);
                }
                else if (HasDropDownItems) Chevron(g, center, scale, ink);
                else
                {
                    var size = Px(18);
                    FluentIcons.Draw(g, _command.Icon, new Rectangle((Width - size) / 2, (Height - size) / 2, size, size), ink);
                }
                return;
            }
            var icon = new Rectangle(Px(11), (Height - Px(18)) / 2, Px(18), Px(18));
            if (_command.Artwork is { } image) PluginIcon.Draw(g, image, icon, ink);
            else FluentIcons.Draw(g, _command.Icon, icon, !p.HighContrast && (Selected || Name is "capture" or "pin") ? p.Accent : ink);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            var text = Rectangle.FromLTRB(Px(40), 0, Width - Px(11), Height);
            if (Name == "keys")
            {
                FluentToggle.DrawSwitch(g, Rectangle.Inflate(rect, -Px(8), 0), scale, Checked);
                text.Width -= Px(46);
            }
            else if (HasDropDownItems)
            {
                Chevron(g, new Point(Width - Px(17), center.Y), scale, ink);
                text.Width -= Px(18);
            }
            else if (ShortcutKeyDisplayString is { Length: > 0 } shortcut)
            {
                var w = Math.Min(text.Width / 2, TextRenderer.MeasureText(shortcut, Font).Width);
                TextRenderer.DrawText(g, shortcut, Font, new Rectangle(text.Right - w, 0, w, Height), p.HighContrast ? ink : p.Muted, flags | TextFormatFlags.Right);
                text.Width -= w + Px(8);
            }
            TextRenderer.DrawText(g, Text, Font, text, ink, flags);
        }

        private static void Chevron(Graphics g, Point center, float scale, Color color)
        {
            using var pen = new Pen(color, 1.3f * scale) { LineJoin = LineJoin.Round };
            float x = center.X - 2 * scale, y = center.Y;
            g.DrawLines(pen, new PointF[] { new(x, y - 4 * scale), new(x + 4 * scale, y), new(x, y + 4 * scale) });
        }
    }
}
