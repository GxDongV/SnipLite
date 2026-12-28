using System.Drawing.Drawing2D;

namespace SnipLite;

internal enum ToastKind { Copy, Color, SaveAs, QuickSave, Pin, Recognition, Configuration, Error, HotkeyConflict }

/// <summary>Small non-activating status card anchored to the active screen.</summary>
internal sealed class Toast : Form
{
    private static Toast? _current;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Label _label;
    private readonly bool _error;
    private readonly Action? _openSettings;

    private readonly ToastKind _kind;
    internal static AppSettings? Preferences { get; private set; }

    internal static void Configure(AppSettings? settings)
    {
        Preferences = settings;
        if (_current is { } current && !Allows(current._kind)) current.Close();
    }

    internal static bool Allows(ToastKind kind) => Preferences is not { } s || s.ShowToast && (kind switch
    {
        ToastKind.Copy => s.CopyToast,
        ToastKind.Color => s.ColorToast,
        ToastKind.SaveAs => s.SaveAsToast,
        ToastKind.QuickSave => s.QuickSaveToast,
        ToastKind.Pin => s.PinToast,
        ToastKind.Recognition => s.RecognitionToast,
        ToastKind.Configuration => s.ConfigurationToast,
        ToastKind.Error => s.ErrorToast,
        ToastKind.HotkeyConflict => s.HotkeyConflictToast,
        _ => false
    });

    private Toast(ToastKind kind, string text, int milliseconds, Action? openSettings = null)
    {
        _kind = kind;
        _error = kind is ToastKind.Error or ToastKind.HotkeyConflict;
        _openSettings = openSettings;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Font = new Font("Microsoft YaHei UI", 9f);

        var measured = TextRenderer.MeasureText(text, Font, new Size(400, 1000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        ClientSize = new Size(Math.Clamp(measured.Width + 78, 240, 480), Math.Max(48, measured.Height + 22));
        _label = new Label
        {
            Text = text,
            AutoSize = false,
            Bounds = new Rectangle(54, 9, ClientSize.Width - 68, ClientSize.Height - 18),
            ForeColor = AppTheme.Current.Text,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        Controls.Add(_label);
        if (openSettings != null)
        {
            _label.UseMnemonic = false;
            _label.AccessibleRole = AccessibleRole.Alert;
            _label.TextAlign = ContentAlignment.TopLeft;
            var scale = DeviceDpi / 96f;
            int Px(int n) => (int)Math.Round(n * scale);
            FluentButton ActionButton(string title)
            {
                var button = new FluentButton { Text = UiText.T(title), Height = Math.Max(Px(30), Font.Height + Px(8)) };
                button.Width = TextRenderer.MeasureText(button.Text, Font).Width + Px(28);
                Controls.Add(button);
                return button;
            }
            var open = ActionButton("前往设置");
            var dismiss = ActionButton("知道了");
            open.Click += (_, _) => { Close(); openSettings(); };
            dismiss.Click += (_, _) => Close();
            var area = Screen.FromPoint(Win32.CursorPosition()).WorkingArea;
            var width = Math.Min(area.Width - 48, Math.Max(Px(380), open.Width + dismiss.Width + Px(44)));
            var textWidth = width - _label.Left - Px(14);
            var height = Math.Min(area.Height / 2, FluentSettingsLayout.TextHeight(_label, textWidth));
            _label.Size = new Size(textWidth, height);
            dismiss.Location = new Point(width - dismiss.Width - Px(14), _label.Bottom + Px(12));
            open.Location = new Point(dismiss.Left - Px(8) - open.Width, dismiss.Top);
            ClientSize = new Size(width, dismiss.Bottom + Px(12));
        }

        _timer = new System.Windows.Forms.Timer { Interval = milliseconds };
        _timer.Tick += (_, _) => Close();
        ApplyTheme();
        AppTheme.Changed += ApplyTheme;
    }

    private void ApplyTheme()
    {
        BackColor = AppTheme.Current.Window;
        _label.ForeColor = AppTheme.Current.Text;
        foreach (var button in Controls.OfType<FluentButton>())
        {
            button.BackColor = AppTheme.Current.Field;
            button.ForeColor = AppTheme.Current.Text;
        }
        Invalidate();
        AppTheme.ApplyWindow(this);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
            cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
            cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        UpdateShape();
        AppTheme.ApplyWindow(this);

        var area = Screen.FromPoint(Win32.CursorPosition()).WorkingArea;
        Location = new Point(area.Right - Width - 24, area.Bottom - Height - 24);
        _timer.Start();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateShape();
    }

    private void UpdateShape()
    {
        FluentDrawing.ClipToRoundedBounds(this, 12);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // The rounded region and custom paint provide the complete background.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var palette = AppTheme.Current;
        var g = e.Graphics;
        FluentDrawing.Surface(g, ClientRectangle, 12, palette.Card, palette.Border);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var icon = new Rectangle(14, _openSettings == null ? (Height - 28) / 2 : 10, 28, 28);
        var color = _error ? Color.FromArgb(210, 72, 72) : AppTheme.AdaptAccent(palette.Accent);
        using var iconFill = new SolidBrush(Color.FromArgb(28, color));
        using var iconPen = new Pen(color, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.FillEllipse(iconFill, icon);
        g.DrawEllipse(iconPen, icon.X + 1, icon.Y + 1, icon.Width - 2, icon.Height - 2);
        if (_error)
        {
            var x = icon.X + icon.Width / 2f;
            g.DrawLine(iconPen, x, icon.Y + 7, x, icon.Bottom - 10);
            using var dot = new SolidBrush(color);
            g.FillEllipse(dot, x - 1.5f, icon.Bottom - 7, 3, 3);
        }
        else
        {
            g.DrawLine(iconPen, icon.X + 8, icon.Y + 14, icon.X + 12, icon.Y + 18);
            g.DrawLine(iconPen, icon.X + 12, icon.Y + 18, icon.X + 20, icon.Y + 9);
        }
    }

    protected override void OnClick(EventArgs e) => Close();

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        AppTheme.Changed -= ApplyTheme;
        _timer.Stop();
        _timer.Dispose();
        Region?.Dispose();
        if (ReferenceEquals(_current, this)) _current = null;
        base.OnFormClosed(e);
    }

    public static void Show(ToastKind kind, string text)
    {
        if (!Allows(kind)) return;
        _current?.Close();
        _current = new Toast(kind, text, kind == ToastKind.Error ? 4000 : 2200);
        _current.Show();
    }

    public static void Error(string text) => Show(ToastKind.Error, text);

    internal static Toast? HotkeyWarning(string text, Action openSettings)
    {
        if (!Allows(ToastKind.HotkeyConflict)) return null;
        if (_current is { _openSettings: not null } current && current._label.Text == text) return current;
        _current?.Close();
        _current = new Toast(ToastKind.HotkeyConflict, text, 12000, openSettings);
        _current.Show();
        return _current;
    }
}
