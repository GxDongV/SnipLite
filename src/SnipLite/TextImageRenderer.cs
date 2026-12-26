using System.Drawing.Text;
using System.Globalization;

namespace SnipLite;

internal static class TextImageRenderer
{
    public static Bitmap? FromClipboard(IDataObject? data, AppSettings settings, out string? sourceText)
    {
        sourceText = null;
        if (!settings.TextToImage || data is not ITypedDataObject clipboard) return null;
        clipboard.TryGetData<string>(DataFormats.UnicodeText, true, out var text);
        string? html = null;
        if (!settings.IgnoreHtml) clipboard.TryGetData(DataFormats.Html, false, out html);
        var lines = ClipboardText.Read(text ?? "", html);
        if (!lines.Any(line => line.Runs.Any(run => !string.IsNullOrWhiteSpace(run.Text)))) return null;
        sourceText = text;
        if (!string.IsNullOrWhiteSpace(html))
        {
            // Keep the original whitespace when both clipboard formats describe the same text.
            var visible = string.Join(Environment.NewLine, lines.Select(line =>
                line.Marker + string.Concat(line.Runs.Select(run => run.Text))));
            if (string.IsNullOrWhiteSpace(text) || !text.Where(c => !char.IsWhiteSpace(c))
                    .SequenceEqual(visible.Where(c => !char.IsWhiteSpace(c))))
                sourceText = visible;
        }
        return Render(lines, settings);
    }

    private readonly record struct Glyph(string Text, FontStyle Style, float Width);
    private readonly record struct TextSpan(string Text, FontStyle Style, float X);
    private sealed record Row(int Y, HorizontalAlignment Alignment)
    {
        public List<TextSpan> Spans { get; } = [];
        public float Width { get; set; }
    }

    public static Bitmap Render(string text, string? html, AppSettings settings) =>
        Render(ClipboardText.Read(text, settings.IgnoreHtml ? null : html), settings);

    private static Bitmap Render(List<PinTextLine> lines, AppSettings settings)
    {
        var margin = Math.Min(settings.TextImageMargin, (settings.TextImageMaxWidth - 20) / 2);
        var maxWidth = settings.TextImageMaxWidth - margin * 2;
        using var measure = new Bitmap(1, 1);
        using var graphics = Graphics.FromImage(measure);
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        using var format = (StringFormat)StringFormat.GenericTypographic.Clone();
        format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
        var fonts = new Dictionary<FontStyle, Font>();
        Font GetFont(FontStyle style)
        {
            if (!fonts.TryGetValue(style, out var font))
                fonts[style] = font = new Font(settings.TextImageFont, settings.TextImageFontSize, style);
            return font;
        }

        var widths = new Dictionary<PinTextRun, float>();
        float Measure(string value, FontStyle style)
        {
            var key = new PinTextRun(value, style);
            if (!widths.TryGetValue(key, out var width))
            {
                width = graphics.MeasureString(value, GetFont(style), PointF.Empty, format).Width;
                if (widths.Count < 4096) widths.Add(key, width);
            }
            return width;
        }

        try
        {
            var lineHeight = (int)Math.Ceiling(GetFont(FontStyle.Regular).GetHeight(graphics) * 1.15);
            var layout = new List<Row>();
            var y = margin;
            var width = 1f;
            var glyphs = new List<Glyph>();
            foreach (var line in lines)
            {
                if (line.Paragraph) y += lineHeight / 3;
                var indent = Math.Min(maxWidth / 3f, line.Indent * (float)lineHeight);
                var markerX = indent;
                if (line.Marker.Length > 0)
                    indent = Math.Min(maxWidth / 2f, indent + Measure(line.Marker, FontStyle.Regular));

                glyphs.Clear();
                foreach (var run in line.Runs)
                {
                    var elements = StringInfo.GetTextElementEnumerator(run.Text.Replace("\t", "    "));
                    while (elements.MoveNext())
                    {
                        var value = elements.GetTextElement();
                        glyphs.Add(new(value, run.Style, Measure(value, run.Style)));
                    }
                }

                var start = 0;
                do
                {
                    if (y + lineHeight + margin > 30000)
                        throw new InvalidOperationException(UiText.T("文字过长，请分段转换为贴图。"));
                    var row = new Row(y, line.Alignment) { Width = indent };
                    if (start == 0 && line.Marker.Length > 0)
                        row.Spans.Add(new(line.Marker, FontStyle.Regular, markerX));
                    var end = Wrap(glyphs, start, maxWidth - indent);
                    if (end < glyphs.Count)
                        while (end > start + 1 && glyphs[end - 1].Text == " ") end--;
                    while (start < end)
                    {
                        var style = glyphs[start].Style;
                        var span = new System.Text.StringBuilder();
                        do { span.Append(glyphs[start++].Text); }
                        while (start < end && glyphs[start].Style == style);
                        var value = span.ToString();
                        row.Spans.Add(new(value, style, row.Width));
                        row.Width += Measure(value, style);
                    }
                    layout.Add(row);
                    width = Math.Max(width, row.Width);
                    y += lineHeight;
                    while (start < glyphs.Count && glyphs[start].Text == " ") start++;
                } while (start < glyphs.Count);
            }

            var image = new Bitmap(Math.Min(maxWidth, (int)Math.Ceiling(width)) + margin * 2, y + margin);
            try
            {
                using var output = Graphics.FromImage(image);
                output.Clear(Color.FromArgb(settings.TextImageBackground));
                output.TextRenderingHint = graphics.TextRenderingHint;
                using var brush = new SolidBrush(Color.FromArgb(settings.TextImageForeground));
                foreach (var row in layout)
                {
                    var extra = Math.Max(0, image.Width - margin * 2 - row.Width);
                    var offset = row.Alignment switch
                    {
                        HorizontalAlignment.Right => extra,
                        HorizontalAlignment.Center => extra / 2,
                        _ => 0
                    };
                    foreach (var span in row.Spans)
                        output.DrawString(span.Text, GetFont(span.Style), brush, margin + offset + span.X, row.Y, format);
                }
                return image;
            }
            catch
            {
                image.Dispose();
                throw;
            }
        }
        finally
        {
            foreach (var font in fonts.Values) font.Dispose();
        }
    }

    private static int Wrap(List<Glyph> glyphs, int start, float available)
    {
        var lastBreak = start;
        var width = 0f;
        for (var i = start; i < glyphs.Count; i++)
        {
            var current = glyphs[i];
            if (i > start)
            {
                if (CanBreak(glyphs[i - 1].Text[0], current.Text[0])) lastBreak = i;
                if (width + current.Width > available)
                {
                    var end = lastBreak > start ? lastBreak : i;
                    // Avoid a one- or two-character Chinese tail on a wide line.
                    var balanced = glyphs.Count - 4;
                    if (end - start >= 12 && end > balanced &&
                        glyphs[balanced].Text[0] is >= '\u3400' and <= '\u9fff' &&
                        CanBreak(glyphs[balanced - 1].Text[0], glyphs[balanced].Text[0]))
                        return balanced;
                    return end;
                }
            }
            width += current.Width;
        }
        return glyphs.Count;
    }

    private static bool CanBreak(char left, char right)
    {
        const string opening = "（《【「『〈“‘([{";
        const string closing = "。，、；：？！…）》】」』〉”’.,;:!?%)]}";
        if (opening.Contains(left) || closing.Contains(right) || left == '\u00a0' || right == '\u00a0') return false;
        static bool Word(char c) => char.IsAsciiLetterOrDigit(c) || c is '_' or '.';
        return !Word(left) || !Word(right);
    }
}
