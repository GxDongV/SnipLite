using System.Runtime.InteropServices;

namespace SnipLite;

// NotifyIcon.Visible records intent even when Explorer rejects the initial registration.
// Keep a single (window, id) pair and retry only while the shell is unavailable.
internal sealed class ResidentTrayIcon : NativeWindow, IDisposable
{
    internal enum Operation : uint { Add, Modify, Delete }
    private const int Callback = 0x8001, IconId = 1;
    private static readonly int TaskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly System.Windows.Forms.Timer _retry = new();
    private readonly Func<Operation, bool> _notify;
    private Icon? _image;
    private string _tip = "";
    private int _delay = 500;
    private bool _registered;

    private readonly System.Windows.Forms.Timer _singleClick = new();
    private bool _doubleClick;
    internal event Action<bool>? LeftClicked;
    internal event Action<Point>? MenuRequested;

    internal ResidentTrayIcon(Func<Operation, bool>? notify = null)
    {
        _notify = notify ?? NotifyShell;
        // Broadcasts do not reach message-only windows.
        CreateHandle(new CreateParams { Caption = "SnipLite.Tray", ExStyle = 0x80 });
        _retry.Tick += (_, _) => EnsureRegistered();
        _singleClick.Tick += (_, _) => CompleteSingleClick();
    }

    private void CompleteSingleClick()
    {
        if (!_singleClick.Enabled) return;
        _singleClick.Stop();
        LeftClicked?.Invoke(false);
    }

    internal void Update(Icon image, string tip)
    {
        var previous = _image;
        _image = image;
        _tip = tip;
        previous?.Dispose();
        EnsureRegistered();
    }

    private void EnsureRegistered()
    {
        if (_image is null) return;
        _retry.Stop();
        if (_registered && _notify(Operation.Modify)) return;
        // An earlier add can time out but still reach Explorer. Modify covers that case.
        _registered = _notify(Operation.Add) || _notify(Operation.Modify);
        if (_registered)
        {
            _delay = 500;
            // Check once after logon settles. A successful modify stops the timer.
            _retry.Interval = 5000;
        }
        else
        {
            if (_delay == 500) AppLog.Write("Tray registration pending, retrying when Explorer is ready.");
            _retry.Interval = _delay;
            _delay = Math.Min(_delay * 2, 30000);
        }
        _retry.Start();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == TaskbarCreated && TaskbarCreated != 0 && _image != null)
        {
            // Let Explorer finish creating the notification area before calling into it.
            _retry.Stop();
            _retry.Interval = 500;
            _retry.Start();
            return;
        }
        if (m.Msg == Callback && m.WParam == IconId)
        {
            switch ((int)m.LParam)
            {
                case 0x0201: // A new down instead of DBLCLK means two independent clicks.
                    CompleteSingleClick();
                    _doubleClick = false;
                    break;
                case 0x0203: // WM_LBUTTONDBLCLK replaces the second down
                    _singleClick.Stop();
                    _doubleClick = true;
                    break;
                case 0x0202: // WM_LBUTTONUP
                    if (_doubleClick)
                    {
                        _doubleClick = false;
                        LeftClicked?.Invoke(true);
                    }
                    else
                    {
                        _singleClick.Interval = SystemInformation.DoubleClickTime;
                        _singleClick.Start();
                    }
                    break;
                case 0x0205: // WM_RBUTTONUP
                    _singleClick.Stop();
                    _doubleClick = false;
                    MenuRequested?.Invoke(Cursor.Position);
                    break;
            }
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (Handle == IntPtr.Zero) return;
        _singleClick.Dispose();
        _retry.Dispose();
        if (_image != null) _notify(Operation.Delete);
        _image?.Dispose();
        _image = null;
        DestroyHandle();
    }

    private bool NotifyShell(Operation operation)
    {
        var data = new NotifyIconData
        {
            Size = Marshal.SizeOf<NotifyIconData>(), Window = Handle, Id = IconId,
            Flags = 1 | 2 | 4, // NIF_MESSAGE | NIF_ICON | NIF_TIP
            Message = Callback, Icon = _image!.Handle, Tip = _tip
        };
        return Shell_NotifyIconW(operation, ref data);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int Size;
        public nint Window;
        public int Id, Flags, Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public int State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public int Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public int InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern bool Shell_NotifyIconW(Operation operation, ref NotifyIconData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);
}
