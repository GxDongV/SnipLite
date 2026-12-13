namespace SnipLite;

internal static class AnnotationOptions
{
    internal static void ShowSizePicker(Control owner, Rectangle anchor, AnnotationBar bar,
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
        FluentChooser.Show(owner, anchor, sizes.Select(size => $"{size:0.#} pt").ToArray(),
            Array.IndexOf(sizes, number.Value), index => ApplySize((float)sizes[index]), (int)(144 * bar.Scale),
            opening, header: new FluentInputFrame(number), current: () => Array.IndexOf(sizes, number.Value));
    }

    internal static void ShowFontPicker(Control owner, Rectangle anchor, AnnotationBar bar,
        Action<ContextMenuStrip>? opening, Action changed)
    {
        var families = FontFamily.Families;
        string[] names;
        try { names = families.Select(family => family.Name).Distinct().Order().ToArray(); }
        finally { foreach (var family in families) family.Dispose(); }
        var selected = Array.FindIndex(names, name => string.Equals(name, bar.FontFamily, StringComparison.OrdinalIgnoreCase));
        FluentChooser.Show(owner, anchor, names, selected, index =>
        {
            bar.FontFamily = names[index];
            changed();
            owner.Invalidate();
        }, (int)(260 * bar.Scale), opening);
    }

    internal static void ShowArrowPicker(Control owner, Rectangle anchor, AnnotationBar bar,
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
        FluentChooser.Show(owner, anchor, choices.Select(choice => UiText.T(choice.Label)).ToArray(),
            Array.FindIndex(choices, choice => choice.Style == bar.ArrowStyle), index =>
            {
                var style = choices[index].Style;
                bar.ArrowStyle = style;
                changed(style);
                owner.Invalidate();
            }, (int)(220 * bar.Scale), opening, drawPreview: (graphics, bounds, index) =>
            {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var y = bounds.Top + bounds.Height / 2;
                var arrow = new ArrowShape
                {
                    Start = new Point(bounds.Left, y),
                    End = new Point(bounds.Right, y),
                    Width = 2.2f * bar.Scale,
                    Color = AppTheme.Current.Text,
                    Style = choices[index].Style
                };
                arrow.Render(graphics, source);
            });
    }
}
