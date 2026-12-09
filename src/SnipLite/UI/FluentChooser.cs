namespace SnipLite;

internal static class FluentChooser
{
    private const TextFormatFlags RowText = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
        | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

    internal static Button Create(IReadOnlyList<string> options, int selected, Action<int> onChange, bool nativeLanguages = false)
    {
        selected = options.Count == 0 ? -1 : Math.Clamp(selected, 0, options.Count - 1);
        var button = CreateButton(owner =>
        {
            var labels = nativeLanguages ? options : options.Select(option => UiText.T(option)).ToArray();
            Show(owner, owner.ClientRectangle, labels, selected, index =>
            {
                selected = index;
                owner.Text = labels[index];
                onChange(index);
            });
        });
        button.Tag = nativeLanguages ? "localization:native" : null;
        button.Enabled = selected >= 0;
        if (button.Enabled) button.Text = options[selected];
        return button;
    }

    internal static Button CreateButton(Action<Button> open, Func<Color>? backdropColor = null)
    {
        var button = new FluentButton
        {
            DropDown = true,
            BackdropColor = backdropColor,
            BackColor = AppTheme.Current.Field,
            ForeColor = AppTheme.Current.Text,
            TextAlign = ContentAlignment.MiddleLeft
        };
        button.Click += (_, _) => open(button);
        button.MouseUp += (_, e) =>
        {
            if (button.Enabled && e.Button == MouseButtons.Right) open(button);
        };
        button.PreviewKeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Down or Keys.Up or Keys.F4) e.IsInputKey = true;
        };
        button.KeyDown += (_, e) =>
        {
            if (e.KeyCode is not (Keys.Down or Keys.Up or Keys.F4)) return;
            e.Handled = e.SuppressKeyPress = true;
            open(button);
        };
        return button;
    }

    internal static Rectangle DrawField(Graphics graphics, Rectangle bounds, float scale, Color surface, Color border)
    {
        FluentDrawing.Surface(graphics, bounds, 5 * scale, surface, border);
        var arrow = new RectangleF(bounds.Right - 23 * scale, bounds.Top + (bounds.Height - 16 * scale) / 2,
            16 * scale, 16 * scale);
        FluentIcons.Draw(graphics, "chevron", arrow, AppTheme.Current.Muted);
        return Rectangle.FromLTRB(bounds.Left + (int)(7 * scale), bounds.Top,
            Math.Max(bounds.Left + (int)(7 * scale), bounds.Right - (int)(24 * scale)), bounds.Bottom);
    }

    internal static void Show(Control owner, Rectangle anchor, IReadOnlyList<string> options, int selected,
        Action<int> onChange, int minimumWidth = 0, Action<ContextMenuStrip>? opening = null,
        Control? header = null, Action<Graphics, Rectangle, int>? drawPreview = null)
    {
        if (!owner.Enabled || options.Count == 0)
        {
            header?.Dispose();
            return;
        }

        var scale = owner.DeviceDpi / 96f;
        int Px(int value) => (int)Math.Round(value * scale);
        var menu = CreatePopup();
        var list = new ChoiceList
        {
            AccessibleName = owner.AccessibleName ?? (owner is Button ? owner.Text : null),
            Font = menu.Font,
            BackColor = SnipMenuRenderer.Back,
            ForeColor = AppTheme.Current.Text,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            IntegralHeight = false,
            ItemHeight = Px(32)
        };
        list.Items.AddRange(options.Cast<object>().ToArray());
        list.SelectedIndex = selected;
        list.Height = Math.Min(8, options.Count) * list.ItemHeight;

        var textInset = Px(26);
        var previewWidth = drawPreview is null ? 0 : Px(66);
        var textWidth = options.Max(option => TextRenderer.MeasureText(option, list.Font, Size.Empty, RowText).Width);
        var width = Math.Max(minimumWidth, textWidth + textInset + previewWidth + Px(28));
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Bounds.IsEmpty) return;
            using var buffer = BufferedGraphicsManager.Current.Allocate(e.Graphics, e.Bounds);
            var graphics = buffer.Graphics;
            using var background = new SolidBrush(SnipMenuRenderer.Back);
            graphics.FillRectangle(background, e.Bounds);
            if (e.Index == list.HighlightedIndex)
                SnipMenuRenderer.DrawHighlight(graphics, e.Bounds, scale);
            if (e.Index == selected)
                SnipMenuRenderer.DrawTick(graphics, e.Bounds.Left + Px(12), e.Bounds.Top + e.Bounds.Height / 2, Px(4));

            var textBounds = Rectangle.FromLTRB(e.Bounds.Left + textInset, e.Bounds.Top,
                Math.Max(e.Bounds.Left + textInset, e.Bounds.Right - previewWidth - Px(5)), e.Bounds.Bottom);
            TextRenderer.DrawText(graphics, options[e.Index], list.Font, textBounds, AppTheme.Current.Text,
                RowText | TextFormatFlags.PreserveGraphicsTranslateTransform);
            if (drawPreview is not null)
            {
                var previewBounds = new Rectangle(e.Bounds.Right - previewWidth, e.Bounds.Top,
                    previewWidth - Px(12), e.Bounds.Height);
                if (previewBounds.Left >= e.Bounds.Left + textInset) drawPreview(graphics, previewBounds, e.Index);
            }
            buffer.Render();
        };

        list.Confirmed += index =>
        {
            menu.Close(ToolStripDropDownCloseReason.ItemClicked);
            if (owner.Enabled && !owner.IsDisposed) onChange(index);
        };
        list.Dismissed += () => menu.Close(ToolStripDropDownCloseReason.Keyboard);
        menu.Opened += (_, _) =>
        {
            var rows = Math.Max(1, list.ClientSize.Height / list.ItemHeight);
            if (selected >= 0) list.TopIndex = Math.Clamp(selected - rows / 2, 0, Math.Max(0, options.Count - rows));
            list.Focus();
        };

        ShowPopup(owner, anchor, menu, Math.Max(width, header?.Width ?? 0), opening,
            header is null ? [list] : [header, list]);
    }

    internal static void ShowControl(Control owner, Rectangle anchor, Control content,
        Action<ContextMenuStrip>? opening = null) =>
        ShowPopup(owner, anchor, CreatePopup(), content.Width + (int)Math.Round(16 * owner.DeviceDpi / 96f), opening, [content]);

    private static ContextMenuStrip CreatePopup()
    {
        var menu = SnipMenu.Create(roundedPopup: true);
        menu.ShowCheckMargin = false;
        menu.LayoutStyle = ToolStripLayoutStyle.Flow;
        if (menu.LayoutSettings is FlowLayoutSettings flow)
        {
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
        }
        return menu;
    }

    private static void ShowPopup(Control owner, Rectangle anchor, ContextMenuStrip menu, int width,
        Action<ContextMenuStrip>? opening, Control[] contents)
    {
        var screenAnchor = owner.RectangleToScreen(anchor);
        var area = Screen.FromRectangle(screenAnchor).WorkingArea;
        var gap = Math.Max(2, owner.DeviceDpi / 32);
        var above = Math.Clamp(screenAnchor.Top - gap, area.Top, area.Bottom);
        var below = Math.Clamp(screenAnchor.Bottom + gap, area.Top, area.Bottom);
        var aboveSpace = above - area.Top;
        var belowSpace = area.Bottom - below;
        var height = contents.Sum(content => content.Height) + menu.Padding.Vertical;
        var opensAbove = height > belowSpace && aboveSpace > belowSpace;
        var room = opensAbove ? aboveSpace : belowSpace;
        if (contents[^1] is ChoiceList list)
        {
            var fixedHeight = height - list.Height;
            var rows = Math.Clamp((room - fixedHeight) / list.ItemHeight, 1, list.Height / list.ItemHeight);
            list.Height = rows * list.ItemHeight;
            list.ScrollAlwaysVisible = rows < list.Items.Count;
            height = fixedHeight + list.Height;
        }

        width = Math.Clamp(width, 1, area.Width);
        height = Math.Min(height, area.Height);
        menu.AutoSize = false;
        menu.Size = new Size(width, height);
        foreach (var content in contents)
        {
            menu.Items.Add(new ToolStripControlHost(content)
            {
                AutoSize = false,
                Size = new Size(Math.Max(1, width - menu.Padding.Horizontal), content.Height),
                Margin = Padding.Empty,
                Padding = Padding.Empty
            });
        }
        menu.PerformLayout();
        foreach (ToolStripItem host in menu.Items)
            host.Width = Math.Max(1, menu.ClientSize.Width - host.Bounds.Left - menu.Padding.Right);

        menu.Closed += (_, e) =>
        {
            if (owner is Button && owner.CanFocus
                && e.CloseReason is ToolStripDropDownCloseReason.ItemClicked or ToolStripDropDownCloseReason.Keyboard)
                owner.Focus();
            // The popup can close inside a hosted control's native input handler.
            if (menu.IsHandleCreated) menu.BeginInvoke(new Action(menu.Dispose));
        };
        opening?.Invoke(menu);
        var location = new Point(Math.Clamp(screenAnchor.Left, area.Left, area.Right - width),
            Math.Clamp(opensAbove ? above - height : below, area.Top, Math.Max(area.Top, area.Bottom - height)));
        menu.Show(owner, owner.PointToClient(location));
        if (!menu.Visible) SnipMenu.DisposeAfterClose(menu);
    }

    private sealed class ChoiceList : ListBox
    {
        private int _hovered = -1;
        internal int HighlightedIndex => _hovered >= 0 ? _hovered : SelectedIndex;
        internal event Action<int>? Confirmed;
        internal event Action? Dismissed;

        public ChoiceList() => SetStyle(ControlStyles.Opaque, true);

        private void PreviewRow(int index)
        {
            if (_hovered == index) return;
            var previous = HighlightedIndex;
            _hovered = index;
            if (previous >= 0) Invalidate(GetItemRectangle(previous));
            if (HighlightedIndex >= 0) Invalidate(GetItemRectangle(HighlightedIndex));
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PreviewRow(IndexFromPoint(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            PreviewRow(-1);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_hovered >= 0) PreviewRow(IndexFromPoint(e.Location));
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var index = IndexFromPoint(e.Location);
            if (e.Button == MouseButtons.Left && index >= 0) Confirmed?.Invoke(index);
        }

        protected override bool IsInputKey(Keys keyData) =>
            (keyData & Keys.KeyCode) is Keys.Enter or Keys.Escape || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            PreviewRow(-1);
            if (e.KeyCode is Keys.Enter or Keys.Escape)
            {
                e.Handled = e.SuppressKeyPress = true;
                if (e.KeyCode == Keys.Escape) Dismissed?.Invoke();
                else if (SelectedIndex >= 0) Confirmed?.Invoke(SelectedIndex);
                return;
            }

            base.OnKeyDown(e);
        }
    }
}
