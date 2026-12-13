using System.Runtime.InteropServices;

namespace SnipLite;

internal sealed class FluentDialog : Form
{
    private float Radius => 10 * DeviceDpi / 96f;

    internal FluentDialog()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = AppTheme.Current.Window;
    }

    internal FlowLayoutPanel CreateContent(int inset)
    {
        // Keep child backgrounds inside the outline, including at the rounded corners.
        Padding = new Padding(inset);
        var panel = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Location = new Point(inset, inset), Margin = Padding.Empty
        };
        Controls.Add(panel);
        return panel;
    }

    internal void ConfigureActions(FluentButton primary, FluentButton cancel, Label? hint = null)
    {
        AcceptButton = primary;
        CancelButton = cancel;
        primary.AccentAction = true;
        void UpdatePrimary()
        {
            var theme = AppTheme.Current;
            primary.BackColor = primary.Enabled ? theme.Accent : theme.Field;
            primary.ForeColor = theme.OnAccent;
            primary.FlatAppearance.MouseOverBackColor = theme.AccentHover;
            primary.FlatAppearance.MouseDownBackColor = theme.AccentPressed;
        }
        void ApplyTheme()
        {
            AppTheme.Apply(this);
            AppTheme.ApplyWindow(this);
            if (hint is { AccessibleRole: AccessibleRole.StaticText }) hint.ForeColor = AppTheme.Current.Muted;
            UpdatePrimary();
        }
        primary.EnabledChanged += (_, _) => UpdatePrimary();
        HandleCreated += (_, _) => ApplyTheme();
        AppTheme.Changed += ApplyTheme;
        Disposed += (_, _) => AppTheme.Changed -= ApplyTheme;
    }

    internal void EnableTitleDrag(Control title)
    {
        title.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0x00A1, 2, 0); // WM_NCLBUTTONDOWN, HTCAPTION
        };
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FluentDrawing.ClipToRoundedBounds(this, Radius);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var palette = AppTheme.Current;
        var edge = palette.HighContrast ? palette.Border : Color.FromArgb(100, palette.Muted);
        e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        FluentDrawing.Surface(e.Graphics, ClientRectangle, Radius, null, edge);
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wordParam, nint longParam);
}
