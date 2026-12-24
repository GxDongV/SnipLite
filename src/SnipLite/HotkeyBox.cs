namespace SnipLite;

internal static class HotkeyDefinitions
{
    internal const string QuickCopyLabel = "快速截屏";
    internal const string QuickOcrLabel = "快速识别并复制文字";
    internal static readonly (string Label, string Name, Func<AppSettings, Keys> Read)[] Items =
    {
        ("截屏", nameof(AppSettings.CaptureHotkey), static s => s.CaptureHotkey),
        (QuickCopyLabel, nameof(AppSettings.CopyCaptureHotkey), static s => s.CopyCaptureHotkey),
        ("自定义截屏", nameof(AppSettings.CustomCaptureHotkey), static s => s.CustomCaptureHotkey),
        ("贴图", nameof(AppSettings.PinHotkey), static s => s.PinHotkey),
        ("隐藏 / 显示所有贴图", nameof(AppSettings.TogglePinsHotkey), static s => s.TogglePinsHotkey),
        ("切换到另一贴图分组", nameof(AppSettings.SwitchGroupHotkey), static s => s.SwitchGroupHotkey),
        ("鼠标穿透开关", nameof(AppSettings.MouseThroughHotkey), static s => s.MouseThroughHotkey),
        ("文字识别", nameof(AppSettings.OcrHotkey), static s => s.OcrHotkey),
        (QuickOcrLabel, nameof(AppSettings.QuickOcrHotkey), static s => s.QuickOcrHotkey),
        ("截图翻译", nameof(AppSettings.TranslationHotkey), static s => s.TranslationHotkey),
        ("二维码识别", nameof(AppSettings.QrHotkey), static s => s.QrHotkey),
        ("复制坐标（截图中）", nameof(AppSettings.CopyCoordinatesHotkey), static s => s.CopyCoordinatesHotkey),
    };

    internal static Dictionary<string, Keys> GlobalBindings(AppSettings settings)
    {
        if (!settings.HotkeysEnabled) return [];
        var result = new Dictionary<string, Keys>(Items.Length);
        foreach (var (_, name, read) in Items)
        {
            if (name == nameof(AppSettings.CopyCoordinatesHotkey)) continue;
            var key = read(settings);
            if (key != Keys.None) result.Add(name, key);
        }
        return result;
    }

    internal static bool SameBindings(Dictionary<string, Keys>? previous, Dictionary<string, Keys> current)
    {
        if (previous is null || previous.Count != current.Count) return false;
        foreach (var (id, key) in current)
            if (!previous.TryGetValue(id, out var old) || old != key) return false;
        return true;
    }

    public const Keys WindowsModifier = (Keys)0x80000;
    public static Keys WithWindowsKey(Keys keys) =>
        (GetAsyncKeyState((int)Keys.LWin) < 0 || GetAsyncKeyState((int)Keys.RWin) < 0) ? keys | WindowsModifier : keys;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    public static string Format(Keys key) => key == Keys.None ? UiText.T("未设置") :
        (key.HasFlag(WindowsModifier) ? "Win+" : "") + (new KeysConverter().ConvertToString(key & ~WindowsModifier) ?? key.ToString());
}

internal class HotkeyKeycaps : Control
{
    private const TextFormatFlags TextFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine
        | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding;

    private bool _error;

    internal void SetError(bool error)
    {
        if (_error == error) return;
        _error = error;
        Invalidate();
    }

    public HotkeyKeycaps()
    {
        AutoSize = true;
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    internal void SetBinding(Keys binding)
    {
        Text = AccessibleName = HotkeyDefinitions.Format(binding);
        if (AutoSize) Size = GetPreferredSize(Size.Empty);
        Invalidate();
    }

    private int Px(int value) => (int)Math.Round(value * DeviceDpi / 96f);
    private int CapHeight => Math.Max(Px(24), Font.Height + Px(6));
    private string[] KeysToDraw => Text.Split('+', StringSplitOptions.RemoveEmptyEntries);
    private int CapWidth(string key) => Math.Max(Px(24), TextRenderer.MeasureText(key, Font, Size.Empty, TextFlags).Width + Px(14));

    public override Size GetPreferredSize(Size proposedSize)
    {
        var keys = KeysToDraw;
        return new Size(keys.Sum(CapWidth) + Math.Max(0, keys.Length - 1) * Px(4), CapHeight);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (AutoSize) Size = GetPreferredSize(Size.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var palette = AppTheme.Current;
        if (AutoSize) e.Graphics.Clear(palette.Card);
        else
        {
            e.Graphics.Clear(Parent?.BackColor ?? palette.Card);
            e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            FluentDrawing.InputSurface(e.Graphics, ClientRectangle, DeviceDpi / 96f, Focused, ClientRectangle.Contains(PointToClient(Cursor.Position)), _error);
        }
        var x = AutoSize ? 0 : Math.Max(Px(8), (Width - GetPreferredSize(Size.Empty).Width) / 2);
        var y = (Height - CapHeight) / 2;
        foreach (var key in KeysToDraw)
        {
            var cap = new Rectangle(x, y, CapWidth(key), CapHeight);
            FluentDrawing.Surface(e.Graphics, cap, Px(5), AutoSize ? palette.Field : palette.Card, palette.Border);
            TextRenderer.DrawText(e.Graphics, key, Font, cap, palette.Text, TextFlags);
            x = cap.Right + Px(4);
        }
    }
}

internal sealed class HotkeyBox : HotkeyKeycaps
{
    private Keys _binding;
    public event Action<Keys>? BindingChanged;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Keys Binding { get => _binding; set { _binding = value; SetBinding(value); } }

    public HotkeyBox()
    {
        AutoSize = false;
        TabStop = true;
        AccessibleRole = AccessibleRole.Text;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Focus();
        base.OnMouseDown(e);
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        if (key is Keys.Tab or Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        if (key is Keys.ShiftKey or Keys.ControlKey or Keys.Menu or Keys.LWin or Keys.RWin) return true;
        var candidate = HotkeyDefinitions.WithWindowsKey(keyData);
        if (candidate == Keys.Enter) return base.ProcessCmdKey(ref msg, keyData);
        if (candidate == Keys.Space) return true;
        Record(candidate is Keys.Back or Keys.Delete ? Keys.None : candidate);
        return true;
    }

    internal void Record(Keys binding)
    {
        Binding = binding;
        BindingChanged?.Invoke(binding);
    }
}
