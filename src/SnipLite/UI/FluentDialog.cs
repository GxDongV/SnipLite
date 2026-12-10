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
        FluentDrawing.Surface(e.Graphics, ClientRectangle, Radius, null, AppTheme.Current.Border);
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wordParam, nint longParam);
}
