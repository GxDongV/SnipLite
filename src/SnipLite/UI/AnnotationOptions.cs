namespace SnipLite;

internal static class AnnotationOptions
{
    internal static string SequenceSample(StepSequence sequence) =>
        sequence == StepSequence.None ? UiText.T("无序号") :
            string.Join(" ", Enumerable.Range(1, 3).Select(n => StepShape.Label(n, sequence)));

    internal static void ShowStepOption(Control owner, AnnotationBar bar, string id,
        Action<ContextMenuStrip>? opening, Action changed)
    {
        var anchor = bar.PopupAnchor(id);
        if (id == "stepsequence")
        {
            var sequences = Enum.GetValues<StepSequence>();
            FluentChooser.Show(owner, anchor, sequences.Select(SequenceSample).ToArray(), (int)bar.StepSequence, index =>
            {
                if (bar.StepSequence == sequences[index]) return;
                bar.StepSequence = sequences[index];
                changed();
                owner.Invalidate();
            }, (int)(122 * bar.Scale), opening);
            return;
        }
        var picker = new StepPicker(bar, () =>
        {
            changed();
            owner.Invalidate();
        });
        FluentChooser.ShowControl(owner, anchor, picker, menu =>
        {
            opening?.Invoke(menu);
            picker.Confirmed += () => menu.Close();
            menu.Opened += (_, _) => picker.Focus();
        });
    }

    internal static void ShowWidthPicker(Control owner, AnnotationBar bar, string id,
        Action<ContextMenuStrip>? opening, Action<int> changed, Control? canvas = null)
    {
        canvas ??= owner;
        var slider = new AnnotationSizeSlider(bar, id);
        slider.Changed += value =>
        {
            bar.ActiveWidth = value;
            changed(value);
            owner.Invalidate();
        };
        FluentChooser.ShowControl(owner, bar.PopupAnchor(id), slider, menu =>
        {
            opening?.Invoke(menu);
            slider.Dismissed += () => menu.Close();
            menu.Opened += (_, _) => slider.Focus();
            void Preview(Rectangle? bounds)
            {
                if (bar.SizePreview.Popup == bounds) return;
                bar.SizePreview.Popup = bounds;
                if (!canvas.IsDisposed && !canvas.Disposing) canvas.Invalidate();
            }
            slider.DragStarted += () => Preview(menu.Bounds);
            slider.MouseCaptureChanged += (_, _) => { if (!slider.Capture) Preview(null); };
            menu.Closed += (_, _) => Preview(null);
        });
    }

    internal static void ShowSizePicker(Control owner, AnnotationBar bar,
        Action<ContextMenuStrip>? opening, Action changed)
    {
        void ApplySize(float size)
        {
            bar.FontSize = size;
            changed();
            owner.Invalidate();
        }

        var number = new NumericUpDown
        {
            Minimum = 4,
            Maximum = 200,
            DecimalPlaces = 1,
            Value = (decimal)bar.FontSize,
            Width = (int)(120 * bar.Scale),
            AccessibleName = AnnotationBar.Hint("fontsize", bar.OcrMode)
        };
        var sizes = new decimal[] { 8, 10, 12, 14, 16, 18, 20, 24, 28, 32, 36, 48, 64, 72 }
            .Append(number.Value).Distinct().Order().ToArray();
        number.ValueChanged += (_, _) => ApplySize((float)number.Value);
        FluentChooser.Show(owner, bar.PopupAnchor("fontsize"), sizes.Select(size => $"{size:0.#} pt").ToArray(),
            Array.IndexOf(sizes, number.Value), index => ApplySize((float)sizes[index]), (int)(144 * bar.Scale),
            opening, header: new FluentInputFrame(number), current: () => Array.IndexOf(sizes, number.Value));
    }

    internal static void ShowFontPicker(Control owner, AnnotationBar bar,
        Action<ContextMenuStrip>? opening, Action changed)
    {
        var families = FontFamily.Families;
        string[] names;
        try { names = families.Select(family => family.Name).Distinct().Order().ToArray(); }
        finally { foreach (var family in families) family.Dispose(); }
        var selected = Array.FindIndex(names, name => string.Equals(name, bar.FontFamily, StringComparison.OrdinalIgnoreCase));
        FluentChooser.Show(owner, bar.PopupAnchor("fontfamily"), names, selected, index =>
        {
            bar.FontFamily = names[index];
            changed();
            owner.Invalidate();
        }, (int)(260 * bar.Scale), opening);
    }

    internal static void ShowArrowPicker(Control owner, AnnotationBar bar,
        Action<ContextMenuStrip>? opening, Bitmap source, Action<ArrowStyle> changed)
    {
        var choices = new (ArrowStyle Style, string Label)[]
        {
            (ArrowStyle.Line, "直线"),
            (ArrowStyle.Solid, "实心箭头"),
            (ArrowStyle.Open, "开放箭头"),
            (ArrowStyle.Outline, "空心箭头"),
            (ArrowStyle.Double, "双向箭头"),
            (ArrowStyle.TaperedSolid, "楔形实心箭头"),
            (ArrowStyle.TaperedOutline, "楔形空心箭头")
        };
        FluentChooser.Show(owner, bar.PopupAnchor("arrowstyle"), choices.Select(choice => UiText.T(choice.Label)).ToArray(),
            Array.FindIndex(choices, choice => choice.Style == bar.ArrowStyle), index =>
            {
                var style = choices[index].Style;
                bar.ArrowStyle = style;
                changed(style);
                owner.Invalidate();
            }, (int)(168 * bar.Scale), opening, drawOption: (graphics, bounds, index, ink) =>
            {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var y = bounds.Top + bounds.Height / 2;
                var arrow = new ArrowShape
                {
                    Start = new Point(bounds.Left, y),
                    End = new Point(bounds.Right, y),
                    // Tapered outlines use 40% of the shaft width when rendered.
                    Width = (choices[index].Style == ArrowStyle.TaperedOutline ? 3.5f : 2.2f) * bar.Scale,
                    Color = ink,
                    Style = choices[index].Style
                };
                arrow.Render(graphics, source);
            });
    }
}
