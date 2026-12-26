using System.Drawing.Drawing2D;

namespace SnipLite;

internal static class FluentSettingsLayout
{
    internal static void SizeWindow(Form form, Size preferred, Size minimum, bool initial)
    {
        var scale = form.DeviceDpi / 96f;
        int Px(int value) => (int)Math.Round(value * scale);
        var area = Screen.FromControl(form).WorkingArea;
        var available = new Size(Math.Max(1, area.Width - Px(32)), Math.Max(1, area.Height - Px(64)));
        if (initial)
            form.ClientSize = new Size(Math.Min(Px(preferred.Width), available.Width), Math.Min(Px(preferred.Height), available.Height));
        var frame = form.Size - form.ClientSize;
        form.MinimumSize = new Size(Math.Min(Px(minimum.Width), available.Width) + frame.Width,
            Math.Min(Px(minimum.Height), available.Height) + frame.Height);
    }

    internal static void DrawNavigationItem(Graphics graphics, Rectangle bounds, string title, string icon,
        Font font, float scale, bool selected, bool hovered)
    {
        int Px(int value) => (int)Math.Round(value * scale);
        var palette = AppTheme.Current;
        var background = palette.HighContrast && (selected || hovered) ? palette.Hover : selected ? palette.Card : palette.Hover;
        var foreground = palette.HighContrast && (selected || hovered) ? palette.OnAccent : palette.Text;
        if (selected || hovered)
            FluentDrawing.Surface(graphics, bounds, Px(5), background);
        if (selected)
        {
            var indicator = new Rectangle(bounds.Left, bounds.Top + Px(10), Px(3), bounds.Height - Px(20));
            FluentDrawing.Surface(graphics, indicator, Px(2), palette.Accent);
        }
        FluentIcons.Draw(graphics, icon, new Rectangle(bounds.X + Px(12), bounds.Y + Px(8), Px(20), Px(20)), foreground);
        TextRenderer.DrawText(graphics, title, font,
            new Rectangle(bounds.X + Px(43), bounds.Y, bounds.Width - Px(47), bounds.Height), foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    internal static int NextTab(int current, int count, bool reverse) =>
        (current + (reverse ? count - 1 : 1)) % count;

    private sealed class NavigationPanel : TableLayoutPanel
    {
        internal Action<bool>? Cycle;
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Cycle != null && (keyData == (Keys.Control | Keys.Tab) ||
                keyData == (Keys.Control | Keys.Shift | Keys.Tab)))
            {
                Cycle(keyData.HasFlag(Keys.Shift));
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    internal static Control Navigation((string Title, string Icon, Control Page)[] pages)
    {
        var layout = new NavigationPanel { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 164));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var sidebar = new SettingsSidebar { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(10, 18, 10, 0) };
        var content = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        layout.Controls.Add(sidebar, 0, 0);
        layout.Controls.Add(content, 1, 0);

        var items = new NavigationButton[pages.Length];
        for (var i = 0; i < pages.Length; i++)
        {
            var index = i;
            var (title, icon, page) = pages[i];
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            content.Controls.Add(page);
            var item = items[i] = new NavigationButton(icon) { Text = title, AccessibleName = title, TabIndex = i };
            item.Click += (_, _) => SelectPage(index);
            sidebar.Controls.Add(item);
        }

        void Arrange()
        {
            var scale = sidebar.DeviceDpi / 96f;
            int Px(int value) => (int)Math.Round(value * scale);
            var labelWidth = items.Select(item => TextRenderer.MeasureText(item.Text, item.Font).Width).DefaultIfEmpty().Max();
            var sidebarWidth = Math.Clamp(labelWidth + Px(68), Px(182), Px(246));
            if (layout.ColumnStyles[0].Width != sidebarWidth) layout.ColumnStyles[0].Width = sidebarWidth;
            var height = Math.Max(Px(36), sidebar.Font.Height + Px(12));
            for (var i = 0; i < items.Length; i++)
                items[i].Bounds = new Rectangle(Px(10), Px(18) + (height + Px(4)) * i,
                    Math.Max(1, sidebar.ClientSize.Width - Px(20)), height);
        }
        sidebar.SizeChanged += (_, _) => Arrange();
        sidebar.HandleCreated += (_, _) => Arrange();
        sidebar.FontChanged += (_, _) => Arrange();
        sidebar.DpiChangedAfterParent += (_, _) => Arrange();
        layout.Cycle = reverse =>
        {
            var next = NextTab(Array.FindIndex(items, item => item.Selected), items.Length, reverse);
            items[next].Focus();
            SelectPage(next);
        };
        SelectPage(0);
        return layout;

        void SelectPage(int index)
        {
            for (var i = 0; i < items.Length; i++)
            {
                items[i].Selected = i == index;
                pages[i].Page.Visible = i == index;
            }
        }
    }

    internal static Control Row(string title, Control field)
    {
        var card = new FluentSettingRow { Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        var label = new Label { Text = title, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent };
        field.AccessibleName = title;
        field.Dock = DockStyle.None;
        card.Controls.Add(label);
        card.Controls.Add(field);
        (Control, int)[] fields = [(field, field.Width)];
        var arranging = false;
        void Arrange()
        {
            if (arranging || card.Width <= 0) return;
            arranging = true;
            try
            {
                var scale = card.DeviceDpi / 96f;
                var margin = new Padding(0, 0, 0, (int)Math.Round(6 * scale));
                if (card.Margin != margin) card.Margin = margin;
                var height = Math.Max((int)Math.Round(32 * scale), field.Font.Height + (int)Math.Round(10 * scale));
                if (field.Height != height) field.Height = height;
                LayoutRow(card, label, fields, card.Width, (int)(card.Width * .4f), scale, true);
            }
            finally { arranging = false; }
        }
        card.SizeChanged += (_, _) => Arrange();
        card.HandleCreated += (_, _) => Arrange();
        field.FontChanged += (_, _) => Arrange();
        if (field is Label { AutoSize: true }) field.TextChanged += (_, _) => Arrange();
        card.DpiChangedAfterParent += (_, _) => Arrange();
        return card;
    }

    internal static int TextHeight(Control label, int width) =>
        TextRenderer.MeasureText(label.Text, label.Font, new Size(Math.Max(1, width), int.MaxValue),
            TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak).Height;

    internal static void LayoutRow(FluentSettingRow card, Label? label, (Control Control, int Width)[] fields,
        int width, int fieldStart, float scale, bool stretchFirst, int? rowTop = null)
    {
        int Px(int value) => (int)Math.Round(value * scale);
        var gap = Px(12);
        var right = Math.Max(1, width - Px(14));
        var left = Math.Min(fieldStart, Math.Max(0, right - Px(70)));
        var top = Px(10);
        var height = Px(54);
        var stacked = label is not null && width < Px(560);
        var labelX = Math.Min(Px(48), Math.Max(0, left - gap - 1));
        var labelWidth = Math.Max(1, left - labelX - gap);
        if (label is not null)
        {
            height = Math.Max(height, TextHeight(label, labelWidth) + top * 2);
            if (stacked)
            {
                labelWidth = Math.Max(1, right - labelX);
                label.Bounds = new Rectangle(labelX, top, labelWidth, TextHeight(label, labelWidth));
                top = label.Bottom + Px(8);
                left = Math.Min(Px(14), right - 1);
            }
        }
        var x = left;
        var lineHeight = 0;
        var lineStart = 0;
        // Moving an HWND twice (first horizontally, then vertically) is expensive
        // when every row switches columns. Apply its final bounds once per line.
        Span<(int X, int Width)> positions = stackalloc (int, int)[fields.Length];
        for (var i = 0; i < fields.Length; i++)
        {
            var (control, preferred) = fields[i];
            if (control is Label { AutoSize: true, Text.Length: 0 })
            {
                positions[i] = (x, control.Width);
                continue;
            }
            var available = right - left;
            var wanted = control is Label { AutoSize: true }
                ? TextRenderer.MeasureText(control.Text, control.Font).Width + control.Padding.Horizontal
                : control.AutoSize ? control.PreferredSize.Width : preferred;
            if (stretchFirst && i == 0)
                wanted = Math.Max(Px(100), available - fields.Skip(1).Sum(field => field.Width + gap));
            var fieldWidth = Math.Clamp(wanted, 1, available);
            if (x > left && x + fieldWidth > right)
            {
                PlaceLine(i, positions);
                top += lineHeight + Px(6);
                lineStart = i;
                lineHeight = 0;
                x = left;
            }
            if (control is Label { AutoSize: true } text)
                text.MaximumSize = new Size(fieldWidth, 0);
            positions[i] = (x, fieldWidth);
            lineHeight = Math.Max(lineHeight, control.Height);
            x += fieldWidth + gap;
        }
        if (!stacked && lineStart == 0) top = Math.Max(top, (height - lineHeight) / 2);
        PlaceLine(fields.Length, positions);
        height = Math.Max(height, top + lineHeight + Px(10));
        if (card.Dock == DockStyle.None) card.SetBounds(card.Left, rowTop ?? card.Top, width, height);
        if (label is not null && !stacked) label.Bounds = new Rectangle(labelX, 0, labelWidth, card.Height);

        void PlaceLine(int end, ReadOnlySpan<(int X, int Width)> positions)
        {
            for (var i = lineStart; i < end; i++)
            {
                var control = fields[i].Control;
                var y = top + Math.Max(0, (lineHeight - control.Height) / 2);
                control.SetBounds(positions[i].X, y, positions[i].Width, control.Height);
            }
        }
    }

    private sealed class SettingsSidebar : Panel
    {
        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(AppTheme.Current.Sidebar);
    }

    internal sealed class NavigationButton : CheckBox
    {
        private readonly string _icon;
        private bool _hovered;
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal bool Selected
        {
            get => Checked;
            set { Checked = value; Invalidate(); }
        }

        internal NavigationButton(string icon)
        {
            _icon = icon;
            AutoCheck = false;
            Appearance = Appearance.Button;
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(AppTheme.Current.Sidebar);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            DrawNavigationItem(e.Graphics, ClientRectangle, Text, _icon, Font, DeviceDpi / 96f, Selected, _hovered);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4));
        }
    }
}
