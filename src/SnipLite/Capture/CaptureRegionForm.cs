namespace SnipLite;

internal sealed class CaptureRegionForm : FluentDialog
{
    private readonly NumericUpDown[] _numbers;
    private readonly Size _limit;
    private readonly Font _font;
    private readonly Font _titleFont;
    private readonly Size[] _ratios;
    private int _index;
    private bool _syncing;
    internal Size SelectedRatio => _ratios[_index];
    public Size RegionSize => new((int)_numbers[^2].Value, (int)_numbers[^1].Value);
    public Rectangle RegionBounds => new(_numbers.Length == 4
        ? new Point((int)_numbers[0].Value, (int)_numbers[1].Value) : Point.Empty, RegionSize);

    internal static Size DefaultRegionSize(Size screen) => new(Math.Min(800, screen.Width), Math.Min(500, screen.Height));

    public CaptureRegionForm(AppSettings settings, Size? initialSize = null, Size? maximumSize = null, Size activeRatio = default)
    {
        Text = UiText.T("自定义截屏区域");
        Font = _font = settings.CreateInterfaceFont();
        _titleFont = new Font(Font, FontStyle.Bold);
        StartPosition = initialSize.HasValue ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
        int Px(int n) => (int)Math.Round(n * DeviceDpi / 96f);
        var screen = SystemInformation.VirtualScreen;
        _limit = maximumSize ?? screen.Size;
        var size = initialSize ?? DefaultRegionSize(screen.Size);
        var width = Px(332);
        var height = Math.Max(Px(32), Font.Height + Px(10));
        var panel = CreateContent(Px(20));
        Label Caption(string text, int gap) => new()
        {
            AutoSize = true, Text = text, Margin = new Padding(0, 0, 0, Px(gap)), UseMnemonic = false
        };
        var title = Caption(Text, 16);
        title.Font = _titleFont;
        panel.Controls.Add(title);
        EnableTitleDrag(title);
        var start = initialSize.HasValue ? 2 : 0;
        _numbers = new NumericUpDown[4 - start];
        var labels = new[] { "X", "Y", UiText.T("宽度"), UiText.T("高度") };
        var values = new[] { screen.X, screen.Y, size.Width, size.Height };
        var maxima = new[] { 100000, 100000, _limit.Width, _limit.Height };
        for (int i = start; i < 4; i += 2)
        {
            var row = new Panel { Width = width, Height = height + Font.Height + Px(6), Margin = new Padding(0, 0, 0, Px(12)) };
            var fieldWidth = (width - Px(16)) / 2;
            for (int col = 0; col < 2; col++)
            {
                int n = i + col, min = n < 2 ? -100000 : 1;
                var caption = Caption(labels[n], 0);
                caption.Left = col * (width - fieldWidth);
                var number = _numbers[n - start] = new NumericUpDown
                {
                    AccessibleName = labels[n], Minimum = min, Maximum = maxima[n], Value = Math.Clamp(values[n], min, maxima[n])
                };
                var frame = new FluentInputFrame(number) { Bounds = new Rectangle(caption.Left, row.Height - height, fieldWidth, height) };
                row.Controls.AddRange([caption, frame]);
            }
            panel.Controls.Add(row);
        }

        var preset = Array.IndexOf(AspectRatios.Presets, activeRatio);
        _index = activeRatio.IsEmpty ? 0 : preset >= 0 ? preset + 2 : 1;
        var original = _index == 1 ? activeRatio : size;
        _ratios = [Size.Empty, original, .. AspectRatios.Presets];
        string[] names = [UiText.T("像素尺寸"), UiText.T("原图比例") + $"  ({original.Width} × {original.Height})",
            .. AspectRatios.Presets.Select(p => $"{p.Width} : {p.Height}")];
        var chooser = FluentChooser.Create(names, () => _index, ChooseRatio, nativeLanguages: true);
        chooser.Size = new Size(width, height);
        chooser.AccessibleName = UiText.T("宽高比");
        chooser.Margin = new Padding(0, 0, 0, Px(20));
        panel.Controls.AddRange([Caption(chooser.AccessibleName, 4), chooser]);
        _numbers[^2].ValueChanged += (_, _) => Sync(false);
        _numbers[^1].ValueChanged += (_, _) => Sync(true);

        var actions = new Panel { Size = new Size(width, height), Margin = Padding.Empty };
        var cancel = new FluentButton { Text = UiText.T("取消"), DialogResult = DialogResult.Cancel };
        var ok = new FluentButton { Text = UiText.T(initialSize.HasValue ? "确认" : "开始截图"), DialogResult = DialogResult.OK };
        var primaryWidth = Math.Clamp(TextRenderer.MeasureText(ok.Text, Font).Width + Px(28), Px(94), width / 2);
        ok.Bounds = new Rectangle(width - primaryWidth, 0, primaryWidth, height);
        cancel.Bounds = new Rectangle(ok.Left - Px(102), 0, Px(94), height);
        actions.Controls.AddRange([cancel, ok]);
        panel.Controls.Add(actions);
        ConfigureActions(ok, cancel);
        ActiveControl = _numbers[0];
    }

    private void ChooseRatio(int index)
    {
        _index = index;
        Sync(false);
    }

    private void Sync(bool useHeight)
    {
        if (_syncing || _index == 0) return;
        _syncing = true;
        try
        {
            var size = AspectRatios.Constrain(RegionSize, _ratios[_index], _limit, useHeight);
            _numbers[^2].Value = size.Width;
            _numbers[^1].Value = size.Height;
        }
        finally { _syncing = false; }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { _font?.Dispose(); _titleFont?.Dispose(); }
    }
}
