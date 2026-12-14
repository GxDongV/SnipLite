using System.Drawing.Drawing2D;

namespace SnipLite;

internal enum StepSequence { Decimal, Lowercase, Uppercase, Chinese, None }
internal enum StepStyle { Circle, Square, RoundedSquare }

internal sealed class StepShape : Shape
{
    internal Point Center;
    internal int Number;
    internal StepStyle Style;
    internal StepSequence Sequence;
    internal RectangleF Bounds => new(Center.X - Width / 2, Center.Y - Width / 2, Width, Width);

    public override void DragTo(Point p) => Center = p;

    internal bool Numbered => Sequence != StepSequence.None;

    internal static string Label(int number, StepSequence sequence)
    {
        if (sequence == StepSequence.None) return string.Empty;
        if (sequence == StepSequence.Decimal || number <= 0)
            return number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (sequence == StepSequence.Chinese) return ChineseNumber(number);
        var first = sequence == StepSequence.Lowercase ? 'a' : 'A';
        var result = "";
        while (number > 0)
        {
            --number;
            result = (char)(first + number % 26) + result;
            number /= 26;
        }
        return result;
    }

    private static string ChineseNumber(int number)
    {
        const string digits = "零一二三四五六七八九";
        if (number < 10) return digits[number].ToString();
        var (unit, name) = number switch
        {
            >= 100000000 => (100000000, "亿"), >= 10000 => (10000, "万"),
            >= 1000 => (1000, "千"), >= 100 => (100, "百"), _ => (10, "十")
        };
        var remainder = number % unit;
        var prefix = number < 20 ? "" : ChineseNumber(number / unit);
        if (remainder == 0) return prefix + name;
        var join = remainder < unit / 10 ? "零" : "";
        if (remainder is >= 10 and < 20) join += "一";
        return prefix + name + join + ChineseNumber(remainder);
    }

    internal void ApplyStyle(AnnotationBar bar)
    {
        Style = bar.StepStyle;
        Sequence = bar.StepSequence;
        Fill = bar.Fill;
    }

    public override void Render(Graphics g, Bitmap screen) => Draw(g);

    internal void Draw(Graphics g)
    {
        var bounds = Bounds;
        using var outline = new GraphicsPath();
        if (Style == StepStyle.Circle) outline.AddEllipse(bounds);
        else if (Style == StepStyle.Square) outline.AddRectangle(bounds);
        else
        {
            using var rounded = FluentDrawing.Rounded(bounds, Width * .23f);
            outline.AddPath(rounded, false);
        }
        if (Fill)
        {
            using var background = new SolidBrush(Color);
            g.FillPath(background, outline);
        }
        else
        {
            using var pen = new Pen(Color, Math.Max(1, Width * .075f)) { LineJoin = LineJoin.Round };
            g.DrawPath(pen, outline);
        }
        if (!Numbered) return;
        var ink = !Fill ? Color : AppTheme.ContrastRatio(Color, Color.White) >= 3 ? Color.White : Color.Black;
        using var text = new GraphicsPath();
        using var family = Sequence == StepSequence.Chinese ? new FontFamily("Microsoft YaHei UI") : FontFamily.GenericSansSerif;
        text.AddString(Label(Number, Sequence), family, (int)FontStyle.Bold, 32, Point.Empty, StringFormat.GenericTypographic);
        var inkBounds = text.GetBounds();
        if (inkBounds.IsEmpty) return;
        var scale = Math.Min(Width * .47f / inkBounds.Height, Width * .70f / inkBounds.Width);
        using var placement = new Matrix(scale, 0, 0, scale,
            Center.X - (inkBounds.X + inkBounds.Width / 2) * scale,
            Center.Y - (inkBounds.Y + inkBounds.Height / 2) * scale);
        text.Transform(placement);
        using var foreground = new SolidBrush(ink);
        g.FillPath(foreground, text);
    }
}
