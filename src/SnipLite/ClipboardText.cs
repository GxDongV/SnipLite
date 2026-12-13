using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SnipLite;

internal readonly record struct PinTextRun(string Text, FontStyle Style = FontStyle.Regular);
internal sealed class PinTextLine
{
    public List<PinTextRun> Runs { get; } = [];
    public bool Paragraph { get; init; }
    public string Marker { get; init; } = "";
    public int Indent { get; init; }
    public HorizontalAlignment Alignment { get; init; }
}

// Clipboard HTML is a fragment, often with unbalanced wrappers. Only read text and
// layout hints. Never load a page or fetch linked resources.
internal sealed class ClipboardText
{
    private static readonly Regex Tokens = new(
        """<!--.*?-->|<(?<close>/?)(?<name>[a-zA-Z][\w:-]*)(?:[^"'<>]|"[^"]*"|'[^']*')*>|[^<]+|<""",
        RegexOptions.Singleline, TimeSpan.FromMilliseconds(300));
    private static readonly Regex Spaces = new(@"[ \t\r\n\f]+");
    private static readonly Regex Attributes = new(
        """\s+([\w:-]+)(?:\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s>]+)))?""", RegexOptions.None, TimeSpan.FromMilliseconds(300));
    private static readonly Regex Invisible = new(@"(?:^|;)\s*(?:display\s*:\s*none|visibility\s*:\s*hidden)\b", RegexOptions.IgnoreCase);
    private readonly List<PinTextLine> _lines = [];
    private readonly Stack<(string Tag, FontStyle Style, bool Pre, HorizontalAlignment Alignment)> _styles = new();
    private readonly Stack<int?> _lists = new();
    private FontStyle _style;
    private HorizontalAlignment _alignment;
    private bool _pre;
    private bool _space;
    private int _breaks;
    private bool _blockBoundary;
    private bool _paragraph;
    private string _marker = "";
    private int _cells;

    public static List<PinTextLine> Read(string text, string? html)
    {
        if (!string.IsNullOrWhiteSpace(html))
        {
            try
            {
                var fragment = new ClipboardText();
                fragment.Parse(Fragment(html));
                if (fragment._lines.Count > 0) return fragment._lines;
            }
            catch (RegexMatchTimeoutException) { /* Fall back to the Unicode clipboard format. */ }
        }

        var lines = new List<PinTextLine>();
        foreach (var value in text.ReplaceLineEndings("\n").Split('\n'))
            lines.Add(new PinTextLine { Runs = { new(value) } });
        return lines;
    }

    private static string Fragment(string html)
    {
        const string begin = "<!--StartFragment-->";
        var start = html.IndexOf(begin, StringComparison.OrdinalIgnoreCase);
        var end = html.IndexOf("<!--EndFragment-->", StringComparison.OrdinalIgnoreCase);
        if (start >= 0 && end >= start + begin.Length) return html[(start + begin.Length)..end];
        if (!html.StartsWith("Version:", StringComparison.OrdinalIgnoreCase)) return html;
        var first = html.IndexOf('<');
        var header = first >= 0 ? html[..first] : html;
        // CF_HTML offsets are UTF-8 byte positions from the beginning of the header.
        var from = Regex.Match(header, @"(?im)^StartFragment:\s*(\d+)");
        var to = Regex.Match(header, @"(?im)^EndFragment:\s*(\d+)");
        if (!from.Success && !to.Success) return first >= 0 ? html[first..] : "";
        if (!int.TryParse(from.Groups[1].Value, out start) || !int.TryParse(to.Groups[1].Value, out end) ||
            start < to.Index + to.Length || end <= start) return "";
        var bytes = Encoding.UTF8.GetBytes(html);
        if (end > bytes.Length || (bytes[start] & 0xc0) == 0x80 ||
            (end < bytes.Length && (bytes[end] & 0xc0) == 0x80)) return "";
        return Encoding.UTF8.GetString(bytes, start, end - start);
    }

    private static (bool Hidden, string Css, int Start) ReadAttributes(string tag)
    {
        var css = "";
        var start = 1;
        for (var attr = Attributes.Match(tag); attr.Success; attr = attr.NextMatch())
        {
            var key = attr.Groups[1].Value.ToLowerInvariant();
            if (key == "hidden") return (true, "", 1);
            if (key is not ("style" or "start" or "align")) continue;
            var value = attr.Groups[2].Value + attr.Groups[3].Value + attr.Groups[4].Value;
            if (key == "style") css += ";" + value;
            else if (key == "align") css = "text-align:" + value + ";" + css;
            else if (int.TryParse(value, out var number)) start = number;
        }
        return (Invisible.IsMatch(css), css, start);
    }

    private void Parse(string html)
    {
        string? skip = null;
        var depth = 0;
        for (var token = Tokens.Match(html); token.Success; token = token.NextMatch())
        {
            var tag = token.Groups["name"].Value.ToLowerInvariant();
            var closing = token.Groups["close"].Length > 0;
            if (skip != null)
            {
                if (tag == skip && !token.Value.EndsWith("/>", StringComparison.Ordinal))
                {
                    depth += closing ? -1 : 1;
                    if (depth == 0) skip = null;
                }
                continue;
            }
            if (tag == "")
            {
                if (!token.Value.StartsWith("<!--", StringComparison.Ordinal))
                    Text(WebUtility.HtmlDecode(token.Value));
                continue;
            }
            if (tag is "img" or "input" or "meta" or "link" or "wbr" or "source" or "area" or "base" or "col") continue;
            var attributes = ReadAttributes(token.Value);
            if (!closing && (tag is "head" or "script" or "style" or "template" or "svg" || attributes.Hidden))
            {
                if (tag is not ("br" or "hr") && !token.Value.EndsWith("/>", StringComparison.Ordinal))
                {
                    skip = tag;
                    depth = 1;
                }
                continue;
            }

            switch (tag)
            {
                case "br":
                    if (!closing && !_blockBoundary)
                        _breaks = _pre ? _breaks + 1 : Math.Min(2, _breaks + 1);
                    continue;
                case "ul": case "ol":
                    Boundary();
                    if (closing) _lists.TryPop(out _);
                    else _lists.Push(tag == "ol" ? attributes.Start : null);
                    break;
                case "li":
                    Boundary();
                    _marker = closing ? "" : NextMarker();
                    break;
                case "tr":
                    Boundary();
                    _cells = 0;
                    break;
                case "th": case "td":
                    if (!closing && _cells++ > 0) Append("\t");
                    break;
                case "p": case "blockquote": case "pre":
                case "h1": case "h2": case "h3": case "h4": case "h5": case "h6":
                    Boundary(_lists.Count == 0);
                    break;
                case "article": case "section": case "main": case "header": case "footer":
                case "div": case "table": case "figure": case "figcaption":
                    Boundary();
                    break;
                case "hr":
                    Boundary();
                    continue;
            }
            if (closing)
            {
                if (_styles.TryPeek(out var prior) && prior.Tag == tag)
                    (_, _style, _pre, _alignment) = _styles.Pop();
            }
            else if (!token.Value.EndsWith("/>", StringComparison.Ordinal))
            {
                _styles.Push((tag, _style, _pre, _alignment));
                _pre |= tag == "pre";
                _style |= tag switch
                {
                    "strong" or "b" or "th" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" => FontStyle.Bold,
                    "em" or "i" => FontStyle.Italic,
                    "u" => FontStyle.Underline,
                    "s" or "strike" or "del" => FontStyle.Strikeout,
                    _ => FontStyle.Regular
                };
                if (attributes.Css.Length > 0) ApplyStyle(attributes.Css);
            }
        }
    }

    private void ApplyStyle(string css)
    {
        foreach (var entry in css.ToLowerInvariant().Split(';'))
        {
            var parts = entry.Split(':', 2, StringSplitOptions.TrimEntries);
            if (parts is ["font-weight", "bold" or "bolder" or "600" or "700" or "800" or "900"]) _style |= FontStyle.Bold;
            if (parts is ["font-style", "italic" or "oblique"]) _style |= FontStyle.Italic;
            if (parts is ["text-decoration" or "text-decoration-line", var value])
            {
                if (value.Contains("underline")) _style |= FontStyle.Underline;
                if (value.Contains("line-through")) _style |= FontStyle.Strikeout;
            }
            if (parts is ["white-space", "pre" or "pre-wrap" or "break-spaces"]) _pre = true;
            if (parts is ["text-align", var alignment])
                _alignment = alignment switch
                {
                    "right" or "end" => HorizontalAlignment.Right,
                    "center" => HorizontalAlignment.Center,
                    "left" or "start" => HorizontalAlignment.Left,
                    _ => _alignment
                };
        }
    }

    private string NextMarker()
    {
        if (!_lists.TryPeek(out var number) || number == null) return "•  ";
        _lists.Pop();
        _lists.Push(number + 1);
        return $"{number}. ";
    }

    // Defer a boundary until another piece of visible text arrives. Nested
    // layout containers then share a single break and add no trailing rows.
    private void Boundary(bool paragraph = false)
    {
        _breaks = Math.Max(1, _breaks);
        _blockBoundary = true;
        _paragraph |= paragraph;
        _space = false;
    }

    private void Text(string value)
    {
        if (_pre)
        {
            var rows = value.ReplaceLineEndings("\n").Split('\n');
            for (var i = 0; i < rows.Length; i++)
            {
                if (i > 0) _breaks++;
                if (rows[i].Length > 0) Append(rows[i]);
            }
            return;
        }
        var normalized = Spaces.Replace(value, " ");
        var content = normalized.Trim(' ', '\u200b', '\ufeff');
        if (content.Length > 0 && !(_blockBoundary && string.IsNullOrWhiteSpace(content)))
        {
            if (_lines.Count > 0 && _breaks == 0 && (_space || normalized.StartsWith(' ')))
                content = " " + content;
            Append(content);
        }
        _space = normalized.EndsWith(' ');
    }

    private void Append(string text)
    {
        if (_lines.Count == 0 || _breaks > 0)
        {
            if (_lines.Count > 0)
                for (var i = 1; i < _breaks; i++) _lines.Add(new());
            _lines.Add(new PinTextLine
            {
                Paragraph = _paragraph && _lines.Count > 0 && _breaks == 1,
                Marker = _marker,
                Alignment = _alignment,
                Indent = Math.Max(0, _lists.Count - 1)
            });
            _marker = "";
            _paragraph = false;
            _breaks = 0;
            _blockBoundary = false;
        }
        _lines[^1].Runs.Add(new(text, _style));
    }
}
