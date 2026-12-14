using System.Runtime.InteropServices;

namespace SnipLite;

/// <summary>Keep native resize borders, system commands and DWM corners. Replace only the caption.</summary>
internal class FluentWindow : Form
{
    private const int NcCalcSize = 0x83, NcHitTest = 0x84, NcMouseMove = 0xa0, NcMouseLeave = 0x2a2;
    private const int NcLeftDown = 0xa1, ClientMouseMove = 0x200, LeftUp = 0x202, CaptureChanged = 0x215;
    private const int Client = 1, Caption = 2, MaxButton = 9, TopEdge = 12;
    private const int SystemCommand = 0x112, Restore = 0xf120, Maximize = 0xf030, Minimize = 0xf020;
    private bool _pressingMaximize;
    internal FluentTitleBar TitleBar { get; }

    protected FluentWindow()
    {
        FormBorderStyle = FormBorderStyle.Sizable;
        ShowInTaskbar = true;
        MinimizeBox = true;
        Icon = AppIcon.Window;
        TitleBar = new FluentTitleBar(this) { Dock = DockStyle.Top };
        Controls.Add(TitleBar);
        // Finish the native button's mouse-up and focus handling before minimizing.
        TitleBar.Minimize.Click += (_, _) => BeginInvoke(() =>
        {
            if (!IsDisposed && IsHandleCreated) Command(Minimize);
        });
        TitleBar.Maximize.Click += (_, _) => Command(WindowState == FormWindowState.Maximized ? Restore : Maximize);
        TitleBar.CloseButton.Click += (_, _) => Close();
    }

    private void Command(int id) => SendMessage(Handle, SystemCommand, id, 0);

    internal void RestoreAndActivate()
    {
        if (WindowState == FormWindowState.Minimized) Command(Restore);
        Activate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AppTheme.ApplyWindow(this);
        TitleBar?.Sync();
    }

    protected override void OnLoad(EventArgs e)
    {
        // Dock layout processes children in reverse z-order. Reserve the caption before any tool rows.
        TitleBar.SendToBack();
        base.OnLoad(e);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        TitleBar?.Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState != FormWindowState.Minimized && TitleBar is not null &&
            TitleBar.Maximize.RestoredGlyph != (WindowState == FormWindowState.Maximized)) TitleBar.Sync();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NcCalcSize && m.LParam != 0 && FormBorderStyle == FormBorderStyle.Sizable)
        {
            // Both forms of WM_NCCALCSIZE start with RECT. Keep the native left, right and bottom
            // insets. A maximized HWND extends beyond the work area by its resize border.
            var original = Marshal.PtrToStructure<NativeRect>(m.LParam);
            base.WndProc(ref m);
            var client = Marshal.PtrToStructure<NativeRect>(m.LParam);
            client.Top = original.Top + (IsZoomed(m.HWnd) ? client.Left - original.Left : 0);
            Marshal.StructureToPtr(client, m.LParam, false);
            m.Result = 0;
            return;
        }
        if (TitleBar is not null && IsHandleCreated && !Disposing)
        {
            if (m.Msg == NcHitTest)
            {
                var p = PointToClient(new Point(unchecked((short)m.LParam), unchecked((short)(m.LParam >> 16))));
                if (TitleBar.Bounds.Contains(p))
                {
                    m.Result = TitleBar.HitClientButton(p) ? Client : TitleBar.HitMaximize(p) ? MaxButton :
                        WindowState == FormWindowState.Normal && p.Y < LogicalToDeviceUnits(5) ? TopEdge : Caption;
                    return;
                }
            }
            // A native hit region enables Snap Layouts. Commit only on release over the same button.
            if (m.Msg == NcLeftDown && m.WParam == MaxButton)
            {
                Capture = true;
                _pressingMaximize = true;
                TitleBar.Maximize.SetHot(true, true);
                return;
            }
            if (_pressingMaximize && m.Msg is ClientMouseMove or LeftUp)
            {
                var point = new Point(unchecked((short)m.LParam), unchecked((short)(m.LParam >> 16)));
                var inside = TitleBar.HitMaximize(point);
                if (m.Msg == ClientMouseMove) TitleBar.Maximize.SetHot(inside, inside);
                else
                {
                    Capture = false;
                    if (inside) TitleBar.Maximize.PerformClick();
                }
                return;
            }
            if (m.Msg == CaptureChanged && _pressingMaximize)
            {
                _pressingMaximize = false;
                TitleBar.Maximize.SetHot(false);
            }
            if (!_pressingMaximize && m.Msg is NcMouseMove or NcMouseLeave)
            {
                var hot = m.Msg == NcMouseMove && m.WParam == MaxButton;
                if (hot && !TitleBar.Maximize.Hot)
                {
                    // The maximize region belongs to this HWND, including when the pointer
                    // leaves it directly for a sibling button or another window.
                    var track = new MouseTracking { Size = Marshal.SizeOf<MouseTracking>(), Flags = 0x12, Window = Handle };
                    TrackMouseEvent(ref track); // TME_NONCLIENT | TME_LEAVE
                }
                TitleBar.Maximize.SetHot(hot);
            }
        }
        base.WndProc(ref m);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseTracking { public int Size, Flags; public nint Window; public int HoverTime; }
    [DllImport("user32.dll")] private static extern bool TrackMouseEvent(ref MouseTracking track);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint hwnd);
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hwnd, int msg, nint wParam, nint lParam);
}

internal sealed class FluentTitleBar : Control
{
    private readonly Form _owner;
    private readonly ToolTip _tips = new();
    internal FluentCaptionButton Minimize { get; } = new("minimize");
    internal FluentCaptionButton Maximize { get; } = new("maximize");
    internal FluentCaptionButton CloseButton { get; } = new("close");
    private int Px(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    internal FluentTitleBar(Form owner)
    {
        _owner = owner;
        DoubleBuffered = ResizeRedraw = true;
        TabStop = false;
        AccessibleRole = AccessibleRole.TitleBar;
        Controls.AddRange([Minimize, Maximize, CloseButton]);
        Localization.LanguageService.Changed += Sync;
        Sync();
    }

    internal void Sync()
    {
        if (IsDisposed || Disposing) return;
        Height = Math.Max(Px(40), Font.Height + Px(12));
        var maximized = _owner.WindowState == FormWindowState.Maximized;
        Maximize.RestoredGlyph = maximized;
        void Label(Control button, string source)
        {
            var name = UiText.T(source);
            if (name == button.AccessibleName) return;
            button.AccessibleName = name;
            _tips.SetToolTip(button, name);
            button.Invalidate();
        }
        Label(Minimize, "最小化");
        Label(Maximize, maximized ? "还原" : "最大化");
        Label(CloseButton, "关闭");
        PerformLayout();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Sync(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); if (_owner != null) Sync(); }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_owner is null) return;
        var x = Width - Px(4);
        void Place(Control button, bool visible)
        {
            button.Visible = visible;
            if (!visible) return;
            x -= Px(44);
            button.SetBounds(x, Px(4), Px(44), Math.Max(1, Height - Px(8)));
        }
        Place(CloseButton, _owner.ControlBox);
        Place(Maximize, _owner.ControlBox && _owner.MaximizeBox);
        Place(Minimize, _owner.ControlBox && _owner.MinimizeBox);
    }

    internal bool HitMaximize(Point p) => Maximize.Visible && Maximize.Bounds.Contains(p);
    internal bool HitClientButton(Point p) => Minimize.Visible && Minimize.Bounds.Contains(p) ||
                                              CloseButton.Visible && CloseButton.Bounds.Contains(p);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84)
        {
            var point = PointToClient(new Point(unchecked((short)m.LParam), unchecked((short)(m.LParam >> 16))));
            // Only drag and Snap regions pass through. WinForms rechecks the window under
            // the pointer on release before raising the child button's Click event.
            m.Result = HitClientButton(point) ? 1 : -1;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var palette = AppTheme.Current;
        var g = e.Graphics;
        g.Clear(palette.Window);
        using var line = new Pen(palette.Border);
        g.DrawLine(line, 0, Height - 1, Width, Height - 1);
        var side = Px(20);
        g.DrawIcon(_owner.Icon ?? AppIcon.Window, new Rectangle(Px(14), (Height - side) / 2, side, side));
        var right = Controls.Cast<Control>().Where(c => c.Visible).Select(c => c.Left).DefaultIfEmpty(Width).Min();
        var label = Rectangle.FromLTRB(Px(44), 0, Math.Max(Px(44), right - Px(10)), Height);
        TextRenderer.DrawText(g, _owner.Text, Font, label, palette.Text, TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Localization.LanguageService.Changed -= Sync;
            _tips.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal sealed class FluentCaptionButton : Button
{
    private bool _hot, _pressed;
    internal bool Hot => _hot;
    internal bool RestoredGlyph;
    internal FluentCaptionButton(string name)
    {
        Name = name;
        FlatStyle = FlatStyle.Flat;
        TabStop = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    internal void SetHot(bool hot, bool pressed = false)
    {
        if (_hot == hot && _pressed == pressed) return;
        _hot = hot;
        _pressed = pressed;
        Invalidate();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84 && Name == "maximize") { m.Result = -1; return; }
        base.WndProc(ref m);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); SetHot(true); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHot(false); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _pressed = e.Button == MouseButtons.Left;
        Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) { _pressed = false; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var palette = AppTheme.Current;
        var scale = DeviceDpi / 96f;
        g.Clear(palette.Window);
        var ink = palette.Text;
        if (_hot)
        {
            var danger = Name == "close" && !palette.HighContrast;
            var fill = danger ? Color.FromArgb(_pressed ? 177 : 196, 43, 28) :
                FluentDrawing.ButtonSurface(palette.Window, false, true, _pressed);
            FluentDrawing.Surface(g, Rectangle.Inflate(ClientRectangle, -2, -1), 5 * scale, fill);
            ink = danger ? Color.White : palette.HighContrast ? palette.OnAccent : palette.Text;
        }
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        using var pen = new Pen(ink, Math.Max(1, scale));
        var r = 5 * scale;
        var x = Width / 2f;
        var y = Height / 2f;
        if (Name == "minimize") g.DrawLine(pen, x - r, y, x + r, y);
        else if (Name == "close")
        {
            g.DrawLine(pen, x - r, y - r, x + r, y + r);
            g.DrawLine(pen, x - r, y + r, x + r, y - r);
        }
        else if (RestoredGlyph)
        {
            g.DrawLines(pen, new PointF[] { new(x - 3 * scale, y - 3 * scale), new(x - 3 * scale, y - r),
                new(x + r, y - r), new(x + r, y + 3 * scale), new(x + 3 * scale, y + 3 * scale) });
            g.DrawRectangle(pen, x - r, y - 3 * scale, 8 * scale, 8 * scale);
        }
        else g.DrawRectangle(pen, x - r, y - r, 2 * r, 2 * r);
    }
}
