namespace SnipLite;

internal sealed partial class CaptureForm
{
    private string? _focusedToolbarItem;

    private bool ToolbarItemEnabled(string id) => id switch
    {
        "undo" => CanRestore(_undo),
        "redo" => CanRestore(_redo),
        _ => true
    };

    private string ToolbarItemName(string id)
    {
        if (id.StartsWith("color", StringComparison.Ordinal) && int.TryParse(id.AsSpan(5), out var index)
            && index >= 0 && index < AnnotationBar.Palette.Length)
        {
            var color = AnnotationBar.Palette[index];
            return $"RGB {color.R}, {color.G}, {color.B}";
        }

        var plugin = PluginButtons.FirstOrDefault(button => button.Id == id);
        if (plugin.Id is not null) return plugin.Title;
        if (_bar.EnterActionLabel(id) is { } action) return $"{action} · Enter";
        return id switch
        {
            "undo" => UiText.T("撤销（Ctrl+Z）"),
            "redo" => UiText.T("重做（Ctrl+Y）"),
            "fill" => UiText.T("填充"),
            "pin" when _pinSource != null => UiText.T("更新原贴图（Ctrl+T）"),
            _ => AnnotationBar.Hint(id, _ocrMode)
        };
    }

    private void FocusToolbarItem(string? id)
    {
        if (_focusedToolbarItem == id) return;
        _focusedToolbarItem = id;
        Invalidate(_bar.Bounds);
        if (!IsHandleCreated) return;
        var childIndex = id is null ? -1 : _bar.Items.ToList().FindIndex(item => item.Id == id);
        AccessibilityNotifyClients(AccessibleEvents.Focus, childIndex);
    }

    private void ExecuteToolbarItem(string id)
    {
        if (_ocrMode || _recognitionBusy)
        {
            if (id == "ocr") { ExitRecognition(); return; }
            if (id == "ocrtextcopy") { CopyOcrText(allIfUnselected: true); return; }
            ExitRecognition();
        }

        Command(id);
    }

    private void InvokeToolbarItem(string id)
    {
        if (!_barVisible || _finished || _bar.ItemBounds(id).IsEmpty || !ToolbarItemEnabled(id)) return;
        FocusToolbarItem(id);
        if (id is not ("opacity" or "strength")) ExecuteToolbarItem(id);
    }

    private bool HandleToolbarKey(Keys keyData)
    {
        if (_ime is not null || _pluginPanel is not null || !_barVisible || _finished) return false;

        if (_translationPanel is { ContainsFocus: true } panel)
        {
            if (keyData == Keys.Enter && panel.Controls.OfType<Button>().FirstOrDefault(button => button.Focused) is { } button)
            {
                button.PerformClick();
                return true;
            }
            if (keyData is not (Keys.Tab or (Keys.Shift | Keys.Tab))) return false;

            var forward = keyData == Keys.Tab;
            var current = panel.Controls.Cast<Control>().FirstOrDefault(control => control.ContainsFocus);
            if (!panel.SelectNextControl(current, forward, true, true, false))
            {
                ActiveControl = null;
                Focus();
                if (!forward) FocusToolbarItem(_bar.Items.LastOrDefault(item => ToolbarItemEnabled(item.Id)).Id);
            }
            return true;
        }

        if (keyData is Keys.Tab or (Keys.Shift | Keys.Tab))
        {
            if (_focusedToolbarItem is not null)
            {
                FocusToolbarItem(null);
                if (keyData == Keys.Tab && TranslationVisible
                    && _translationPanel!.SelectNextControl(null, true, true, true, false)) return true;
            }
            else
            {
                var ids = _bar.Items.Select(item => item.Id).Where(ToolbarItemEnabled);
                FocusToolbarItem(keyData == Keys.Tab ? ids.FirstOrDefault() : ids.LastOrDefault());
            }
            return true;
        }

        if (_focusedToolbarItem is not { } focused || !ToolbarItemEnabled(focused)) return false;
        if (keyData is Keys.Enter or Keys.Space)
        {
            InvokeToolbarItem(focused);
            return true;
        }
        if (keyData is not (Keys.Left or Keys.Right or Keys.Up or Keys.Down)) return false;

        if (focused is "opacity" or "strength" && keyData is Keys.Left or Keys.Right)
        {
            var delta = keyData == Keys.Left ? -1 : 1;
            if (focused == "opacity") _bar.MarkerOpacity = Math.Clamp(_bar.MarkerOpacity + delta, 5, 100);
            else _bar.MosaicBlock = Math.Clamp(_bar.MosaicBlock + delta, 2, 40);
            CommitAnnotationSlider(focused);
            Invalidate(_bar.Bounds);
            return true;
        }

        var bounds = _bar.ItemBounds(focused);
        if (bounds.IsEmpty) return false;
        var center = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
        var horizontal = keyData is Keys.Left or Keys.Right;
        var direction = keyData is Keys.Left or Keys.Up ? -1 : 1;
        var next = _bar.Items
            .Where(item => ToolbarItemEnabled(item.Id))
            .Select(item => (item.Id, X: item.Rect.Left + item.Rect.Width / 2 - center.X,
                Y: item.Rect.Top + item.Rect.Height / 2 - center.Y))
            .Where(item => (horizontal ? item.X : item.Y) * direction > 0)
            .OrderBy(item => Math.Abs(item.Y))
            .ThenBy(item => Math.Abs(item.X))
            .FirstOrDefault();
        if (next.Id is not null) FocusToolbarItem(next.Id);
        return true;
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new CaptureAccessibleObject(this);

    private sealed class CaptureAccessibleObject(CaptureForm owner) : ControlAccessibleObject(owner)
    {
        private readonly Dictionary<string, ToolbarItemAccessibleObject> _children = new(StringComparer.Ordinal);
        private int ToolbarCount => owner._barVisible ? owner._bar.Items.Count : 0;

        // Keeping virtual items directly under the client lets a WinEvent child ID identify each command.
        public override int GetChildCount() => ToolbarCount
            + owner.Controls.Cast<Control>().Count(control => control.Visible && control != owner._ime);

        public override AccessibleObject? GetChild(int index)
        {
            if (index < 0) return null;
            if (index < ToolbarCount) return Item(owner._bar.Items[index].Id);
            return owner.Controls.Cast<Control>().Where(control => control.Visible && control != owner._ime)
                .ElementAtOrDefault(index - ToolbarCount)?.AccessibilityObject;
        }

        public override AccessibleObject? GetFocused() =>
            owner._barVisible && owner._focusedToolbarItem is { } id ? Item(id) : base.GetFocused();

        public override AccessibleObject? HitTest(int x, int y) =>
            owner.ToolbarHitTest(owner.PointToClient(new Point(x, y))) is { } id ? Item(id) : base.HitTest(x, y);

        private ToolbarItemAccessibleObject Item(string id)
        {
            if (!_children.TryGetValue(id, out var child)) _children[id] = child = new(owner, this, id);
            return child;
        }
    }

    private sealed class ToolbarItemAccessibleObject(CaptureForm owner, CaptureAccessibleObject parent, string id) : AccessibleObject
    {
        public override AccessibleObject Parent => parent;
        public override string? Name { get => owner.ToolbarItemName(id); set { } }
        public override AccessibleRole Role => id switch
        {
            "stepstart" => AccessibleRole.Text,
            "opacity" or "strength" => AccessibleRole.Slider,
            _ => AccessibleRole.PushButton
        };
        public override string? Description => UiText.T("截图工具栏");
        public override string? DefaultAction => Role == AccessibleRole.Slider ? null : UiText.T("确认");
        public override string? Value
        {
            get => id switch
            {
                "opacity" => $"{owner._bar.MarkerOpacity}%",
                "strength" => owner._bar.MosaicBlock.ToString(),
                "stepstart" => owner._bar.NumberEditor?.Value.ToString(),
                _ => null
            };
            set { }
        }
        public override Rectangle Bounds
        {
            get
            {
                var bounds = owner._bar.ItemBounds(id);
                return owner._barVisible && !bounds.IsEmpty ? owner.RectangleToScreen(bounds) : Rectangle.Empty;
            }
        }
        public override AccessibleStates State
        {
            get
            {
                if (Bounds.IsEmpty) return AccessibleStates.Invisible;
                if (!owner.ToolbarItemEnabled(id)) return AccessibleStates.Unavailable;
                var state = AccessibleStates.Focusable;
                if (owner._focusedToolbarItem == id) state |= AccessibleStates.Focused;
                if (owner._bar.ItemSelected(id)) state |= AccessibleStates.Selected;
                return state;
            }
        }

        public override void DoDefaultAction() => owner.InvokeToolbarItem(id);
        public override void Select(AccessibleSelection flags)
        {
            if (flags.HasFlag(AccessibleSelection.TakeFocus) && !Bounds.IsEmpty && owner.ToolbarItemEnabled(id))
                owner.FocusToolbarItem(id);
        }
    }
}
