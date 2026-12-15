using System.Drawing.Drawing2D;

namespace SnipLite;

internal static class FluentChooser
{
    private const TextFormatFlags OptionText = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
    private const int LeadingInset = 26;
    private const int TrailingInset = 5;
    internal const int Gap = 4;

    internal readonly record struct Anchor(Rectangle Bounds, int? RowGap = null, bool PreferAbove = false)
    {
        public static implicit operator Anchor(Rectangle bounds) => new(bounds);
    }

    internal static Button Create(IReadOnlyList<string> options, int selected, Action<int> onChange, bool nativeLanguages = false)
    {
        selected = options.Count == 0 ? -1 : Math.Clamp(selected, 0, options.Count - 1);
        return Create(options, () => selected, index =>
        {
            onChange(index);
            selected = index;
        }, nativeLanguages);
    }

    internal static Button Create(IReadOnlyList<string> options, Func<int> current, Action<int> onChange, bool nativeLanguages = false)
    {
        string Label(int index) => nativeLanguages ? options[index] : UiText.T(options[index]);
        var button = CreateButton(owner =>
        {
            Show(owner, owner.ClientRectangle, Enumerable.Range(0, options.Count).Select(Label).ToArray(), current(), index =>
            {
                onChange(index);
                if (!owner.IsDisposed && current() is var actual && actual >= 0 && actual < options.Count)
                    owner.Text = Label(actual);
            });
        });
        button.Tag = nativeLanguages ? "localization:native" : null;
        button.Enabled = options.Count > 0;
        if (button.Enabled && current() is var selected && selected >= 0 && selected < options.Count)
            button.Text = options[selected];
        return button;
    }

    internal static Button CreatePluginChoice(IReadOnlyList<string> options, int selected, Action<int> onChange)
    {
        // Plugins can subscribe to the menu before it opens, for example to
        // exclude its window from recording.
        var menu = SnipMenu.Create();
        var button = CreateButton(owner =>
        {
            if (owner.Parent is FluentSettingRow)
            {
                Show(owner, owner.ClientRectangle, options, selected, index => Select(owner, index));
                return;
            }
            var field = owner.RectangleToScreen(owner.ClientRectangle);
            var area = Screen.FromRectangle(field).WorkingArea;
            var size = menu.GetPreferredSize(area.Size);
            var placement = Place(field, area, size.Height, ScaledGap(owner));
            menu.Show(owner, owner.PointToClient(placement.Location(size)));
        });
        button.ContextMenuStrip = menu;
        menu.Opening += (_, e) => { if (button.Parent is FluentSettingRow) e.Cancel = true; };
        button.Disposed += (_, _) => menu.Dispose();
        button.EnabledChanged += (_, _) => { if (!button.Enabled && menu.Visible) menu.Close(); };
        button.Enabled = options.Count > 0;
        if (!button.Enabled) return button;

        selected = Math.Clamp(selected, 0, options.Count - 1);
        button.Text = options[selected];
        for (var i = 0; i < options.Count; i++)
        {
            var index = i;
            var item = SnipMenu.Item(options[index], check: index == selected, iconId: "");
            item.Click += (_, _) => Select(button, index);
            menu.Items.Add(item);
        }
        return button;

        void Select(Button button, int index)
        {
            if (!button.Enabled || button.IsDisposed || index == selected) return;
            onChange(index);
            if (button.IsDisposed) return;
            ((ToolStripMenuItem)menu.Items[selected]).Checked = false;
            selected = index;
            ((ToolStripMenuItem)menu.Items[index]).Checked = true;
            button.Text = options[index];
        }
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
        var palette = AppTheme.Current;
        var ink = palette.HighContrast && surface == palette.Hover ? palette.OnAccent : palette.Muted;
        var x = bounds.Right - 15 * scale;
        var y = bounds.Top + bounds.Height / 2f;
        var half = 4.5f * scale;
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        using var pen = new Pen(ink, Math.Max(1, scale))
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        };
        graphics.DrawLines(pen, new PointF[]
        {
            new(x - half, y - half / 2), new(x, y + half / 2), new(x + half, y - half / 2)
        });
        graphics.Restore(state);
        return Rectangle.FromLTRB(bounds.Left + (int)(7 * scale), bounds.Top,
            Math.Max(bounds.Left + (int)(7 * scale), bounds.Right - (int)(24 * scale)), bounds.Bottom);
    }

    internal static void Show(Control owner, Anchor anchor, IReadOnlyList<string> options, int selected,
        Action<int> onChange, int minimumWidth = 0, Action<ContextMenuStrip>? opening = null,
        Control? header = null, Action<Graphics, Rectangle, int, Color>? drawOption = null, Func<int>? current = null,
        IReadOnlyDictionary<int, string>? groupTitles = null)
    {
        if (!owner.Enabled || options.Count == 0)
        {
            header?.Dispose();
            return;
        }

        var scale = owner.DeviceDpi / 96f;
        int Px(int value) => (int)Math.Round(value * scale);
        var menu = CreatePopup();
        var font = owner is Button ? owner.Font : menu.Font;
        var rowHeight = Math.Max(Px(32), font.Height + Px(8));
        var titleHeight = Math.Max(Px(25), font.Height + Px(4));
        var list = new ChoiceList(groupTitles, titleHeight)
        {
            AccessibleName = owner.AccessibleName ?? (owner is Button ? owner.Text : null),
            Font = font,
            BackColor = SnipMenuRenderer.Back,
            ForeColor = AppTheme.Current.Text,
            BorderStyle = BorderStyle.None,
            DrawMode = groupTitles == null ? DrawMode.OwnerDrawFixed : DrawMode.OwnerDrawVariable,
            IntegralHeight = false,
            ItemHeight = rowHeight
        };
        if (groupTitles != null)
            list.MeasureItem += (_, e) => e.ItemHeight = rowHeight + list.HeaderHeight(e.Index);
        list.Items.AddRange(options.Cast<object>().ToArray());
        list.SelectedIndex = selected;
        list.Height = groupTitles == null ? Math.Min(8, options.Count) * rowHeight
            : options.Count * rowHeight + groupTitles.Count * titleHeight;

        var textInset = Px(LeadingInset);
        var trailingInset = Px(TrailingInset);
        // Graphic options keep their accessible names without reserving space for labels.
        var contentWidth = 0;
        if (drawOption is null || groupTitles != null)
        {
            using var graphics = owner.CreateGraphics();
            IEnumerable<string> labels = drawOption is null ? options : [];
            contentWidth = labels.Concat(groupTitles?.Values ?? []).Select(label => TextRenderer.MeasureText(
                graphics, label, list.Font, new Size(int.MaxValue, int.MaxValue), OptionText).Width)
                .DefaultIfEmpty().Max() + textInset + trailingInset;
        }
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Bounds.IsEmpty) return;
            using var buffer = BufferedGraphicsManager.Current.Allocate(e.Graphics, e.Bounds);
            var graphics = buffer.Graphics;
            using var background = new SolidBrush(SnipMenuRenderer.Back);
            graphics.FillRectangle(background, e.Bounds);
            var palette = AppTheme.Current;
            var row = e.Bounds;
            if (groupTitles != null && groupTitles.TryGetValue(e.Index, out var title))
            {
                var caption = new Rectangle(row.Left + Px(9), row.Top, row.Width - Px(18), titleHeight);
                if (e.Index > 0)
                {
                    using var line = new Pen(palette.Border);
                    graphics.DrawLine(line, caption.Left, caption.Top, caption.Right, caption.Top);
                }
                TextRenderer.DrawText(graphics, title, list.Font, caption, palette.Muted, OptionText
                    | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsTranslateTransform);
                row.Y += titleHeight;
                row.Height -= titleHeight;
            }
            var highlighted = e.Index == list.HighlightedIndex;
            if (highlighted) SnipMenuRenderer.DrawHighlight(graphics, row, scale);
            var textColor = palette.HighContrast && highlighted ? palette.OnAccent : palette.Text;
            var isCurrent = e.Index == (current?.Invoke() ?? selected);
            var marker = palette.HighContrast ? textColor : palette.Accent;
            if (isCurrent)
                SnipMenuRenderer.DrawTick(graphics, row.Left + Px(12), row.Top + row.Height / 2,
                    Px(4), marker);

            if (drawOption is not null)
            {
                var preview = Rectangle.Inflate(row, -textInset, 0);
                if (preview.Width > 0) drawOption(graphics, preview, e.Index, isCurrent ? marker : textColor);
            }
            else
            {
                var textBounds = Rectangle.FromLTRB(row.Left + textInset, row.Top,
                    Math.Max(row.Left + textInset, row.Right - trailingInset), row.Bottom);
                TextRenderer.DrawText(graphics, options[e.Index], list.Font, textBounds, textColor,
                    OptionText | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                    | TextFormatFlags.PreserveGraphicsTranslateTransform);
            }
            buffer.Render();
        };

        list.Confirmed += index => menu.Finish(ToolStripDropDownCloseReason.ItemClicked, () =>
        {
            if (index == (current?.Invoke() ?? selected) || !owner.IsHandleCreated || owner.Disposing) return;
            // A handler can open a modal dialog. Wait for ToolStrip to finish closing first.
            owner.BeginInvoke(() =>
            {
                if (!owner.IsDisposed && owner.Enabled) onChange(index);
            });
        });
        list.Dismissed += () => menu.Finish(ToolStripDropDownCloseReason.Keyboard);
        menu.Opened += (_, _) =>
        {
            var rows = Math.Max(1, list.ClientSize.Height / rowHeight);
            if (selected >= 0 && groupTitles == null) list.TopIndex = Math.Clamp(selected - rows / 2, 0, Math.Max(0, options.Count - rows));
            list.Focus();
        };

        ShowPopup(owner, anchor, menu, minimumWidth, opening,
            header is null ? [list] : [header, list], contentWidth);
    }

    internal static void ShowControl(Control owner, Anchor anchor, Control content,
        Action<ContextMenuStrip>? opening = null) =>
        ShowPopup(owner, anchor, CreatePopup(), 0, opening, [content], content.Width);

    private static ChoicePopup CreatePopup()
    {
        var menu = SnipMenu.Configure(new ChoicePopup());
        menu.ShowCheckMargin = false;
        menu.LayoutStyle = ToolStripLayoutStyle.Flow;
        if (menu.LayoutSettings is FlowLayoutSettings flow)
        {
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
        }
        return menu;
    }

    private static int ScaledGap(Control owner) => (int)Math.Round(Gap * owner.DeviceDpi / 96f);

    internal readonly record struct Placement(Rectangle Area, int Left, int Edge, bool Above, int Room)
    {
        internal Point Location(Size size) => new(
            Math.Clamp(Left, Area.Left, Math.Max(Area.Left, Area.Right - size.Width)),
            Math.Clamp(Above ? Edge - size.Height : Edge, Area.Top, Math.Max(Area.Top, Area.Bottom - size.Height)));
    }

    internal static Placement Place(Rectangle field, Rectangle area, int height, int gap, bool preferAbove = false)
    {
        var above = Math.Clamp(field.Top - gap, area.Top, area.Bottom);
        var below = Math.Clamp(field.Bottom + gap, area.Top, area.Bottom);
        var aboveSpace = above - area.Top;
        var belowSpace = area.Bottom - below;
        return (preferAbove && height <= aboveSpace) || (height > belowSpace && aboveSpace > belowSpace)
            ? new(area, field.Left, above, true, aboveSpace)
            : new(area, field.Left, below, false, belowSpace);
    }

    private static void ShowPopup(Control owner, Anchor anchor, ChoicePopup menu, int minimumWidth,
        Action<ContextMenuStrip>? opening, Control[] contents, int contentWidth)
    {
        var screenAnchor = owner.RectangleToScreen(anchor.Bounds);
        menu.Padding = new Padding(ScaledGap(owner));
        var area = Screen.FromRectangle(screenAnchor).WorkingArea;
        var height = contents.Sum(content => content.Height) + menu.Padding.Vertical;
        var placement = Place(screenAnchor, area, height, anchor.RowGap ?? ScaledGap(owner), anchor.PreferAbove);
        if (contents[^1] is ChoiceList list)
        {
            var fixedHeight = height - list.Height;
            var room = Math.Max(1, placement.Room - fixedHeight);
            if (list.DrawMode == DrawMode.OwnerDrawVariable)
            {
                list.Height = Math.Min(room, list.Height);
                list.ScrollAlwaysVisible = list.Height < height - fixedHeight;
            }
            else
            {
                var rows = Math.Clamp(room / list.ItemHeight, 1, list.Height / list.ItemHeight);
                list.Height = rows * list.ItemHeight;
                list.ScrollAlwaysVisible = rows < list.Items.Count;
            }
            if (list.ScrollAlwaysVisible)
                contentWidth += SystemInformation.GetVerticalScrollBarWidthForDpi(owner.DeviceDpi);
            height = fixedHeight + list.Height;
        }

        var widestControl = contents.Where(content => content is not ChoiceList).Select(content => content.Width).DefaultIfEmpty(0).Max();
        var width = Math.Clamp(Math.Max(Math.Max(minimumWidth, anchor.Bounds.Width),
            Math.Max(contentWidth, widestControl) + menu.Padding.Horizontal), 1, area.Width);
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
            if (menu.IsHandleCreated) menu.BeginInvoke(new Action(menu.Dispose));
        };
        void CloseWithOwner(object? sender, EventArgs e) => menu.CloseWithOwner();
        owner.HandleDestroyed += CloseWithOwner;
        menu.Disposed += (_, _) => owner.HandleDestroyed -= CloseWithOwner;
        opening?.Invoke(menu);
        menu.ShowAt(owner, placement);
        if (!menu.Visible) SnipMenu.DisposeAfterClose(menu);
    }

    private sealed class ChoicePopup : ContextMenuStrip
    {
        // ToolStripDropDownMenu reapplies its check/image gutter during layout.
        // Hosted controls already include their own leading space.
        protected override Padding DefaultPadding => new(ScaledGap(this));

        private readonly UiTransition _transition = new();
        private Action? _commit;
        private bool _finishing;
        private bool _closed;

        internal void CloseWithOwner()
        {
            _commit = null;
            if (!_closed && !IsDisposed && Visible) Close();
        }

        internal void ShowAt(Control owner, Placement placement)
        {
            if (UiTransition.Enabled) Opacity = .85;
            Show(owner, owner.PointToClient(placement.Location(Size)));
            if (!Visible) return;
            // WinForms may adjust the popup size when it first acquires the target monitor's DPI.
            Location = placement.Location(Size);
            _transition.Start(120, progress => Opacity = .85 + .15 * progress);
        }

        internal void Finish(ToolStripDropDownCloseReason reason, Action? commit = null)
        {
            if (_finishing || !Visible) return;
            _finishing = true;
            _commit = commit;
            var opacity = Opacity;
            _transition.Start(85, progress =>
            {
                if (progress >= 1) Close(reason);
                else Opacity = opacity * (1 - .8 * progress);
            });
        }

        protected override void OnClosed(ToolStripDropDownClosedEventArgs e)
        {
            _closed = true;
            _transition.Stop();
            var commit = _commit;
            _commit = null;
            base.OnClosed(e);
            // A click or Enter has already confirmed the option, even if focus leaves during the fade.
            commit?.Invoke();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _transition.Dispose();
            base.Dispose(disposing);
        }
    }

    private sealed class ChoiceList : ListBox
    {
        private int _hovered = -1;
        internal int HighlightedIndex => _hovered >= 0 ? _hovered : SelectedIndex;
        internal event Action<int>? Confirmed;
        internal event Action? Dismissed;

        private readonly IReadOnlyDictionary<int, string>? _titles;
        private readonly int _titleHeight;

        public ChoiceList(IReadOnlyDictionary<int, string>? titles, int titleHeight)
        {
            _titles = titles;
            _titleHeight = titleHeight;
            SetStyle(ControlStyles.Opaque, true);
        }

        // Group captions are part of the first item's drawing area, never list items.
        // Keyboard navigation and callbacks therefore keep the original option indices.
        internal int HeaderHeight(int index) => _titles?.ContainsKey(index) == true ? _titleHeight : 0;

        private bool OnCaption(Point point, int index) =>
            index >= 0 && HeaderHeight(index) > 0 && point.Y < GetItemRectangle(index).Top + _titleHeight;

        private int OptionAt(Point point)
        {
            var index = IndexFromPoint(point);
            return OnCaption(point, index) ? -1 : index;
        }

        protected override void WndProc(ref Message m)
        {
            if (_titles != null && m.Msg is 0x0201 or 0x0203) // WM_LBUTTONDOWN / WM_LBUTTONDBLCLK
            {
                var point = new Point(unchecked((int)m.LParam));
                if (OnCaption(point, IndexFromPoint(point))) return;
            }
            base.WndProc(ref m);
        }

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
            PreviewRow(OptionAt(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            PreviewRow(-1);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_hovered >= 0) PreviewRow(OptionAt(e.Location));
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var index = OptionAt(e.Location);
            if (e.Button == MouseButtons.Left && index >= 0) Confirmed?.Invoke(index);
        }

        protected override bool IsInputKey(Keys keyData) =>
            (keyData & Keys.KeyCode) is Keys.Enter or Keys.Escape || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Enter or Keys.Escape)
            {
                e.Handled = e.SuppressKeyPress = true;
                if (e.KeyCode == Keys.Escape) Dismissed?.Invoke();
                else if (HighlightedIndex >= 0) Confirmed?.Invoke(HighlightedIndex);
                return;
            }

            PreviewRow(-1);
            base.OnKeyDown(e);
        }
    }
}
