using System.Runtime.InteropServices;
using System.Text;

namespace SnipLite;

// SaveFileDialog only reports the final name in FileOk. Follow edits while the
// native dialog exposes a file-name field and the expected pair of file types.
internal sealed class ImageSaveFilter(SaveFileDialog dialog)
{
    private const int FileNameCombo = 0x47c; // cmb13
    private const int FileNameEdit = 0x480; // edt1
    private const int CbGetCount = 0x146;
    private const int CbGetCurSel = 0x147;
    private const int CbFindString = 0x14c;
    private const int CbSetCurSel = 0x14e;
    private const int CbGetDroppedState = 0x157;
    private const int WmCommand = 0x111;
    private const int CbnSelChange = 1;
    private readonly string[] _filters = dialog.Filter.Split('|');
    private readonly StringBuilder _fileName = new(260);
    private string _previousName = dialog.FileName;

    internal DialogResult ShowDialog(IWin32Window owner)
    {
        var ownerHandle = owner.Handle;
        using var timer = new System.Windows.Forms.Timer { Interval = 150 };
        timer.Tick += (_, _) =>
        {
            var window = GetActiveWindow();
            if (window == 0 || Win32.GetWindow(window, Win32.GW_OWNER) != ownerHandle) return;
            var field = GetFocus();
            if (field == 0 || !IsChild(window, field)) return;
            if (GetDlgCtrlID(field) != FileNameEdit && GetDlgCtrlID(GetParent(field)) != FileNameCombo) return;
            Update(window, field);
        };
        timer.Start();
        return dialog.ShowDialog(owner);
    }

    internal void Update(nint window, nint field)
    {
        _fileName.EnsureCapacity(GetWindowTextLength(field) + 1);
        GetWindowText(field, _fileName, _fileName.Capacity);
        if (_fileName.Equals(_previousName.AsSpan())) return;
        _previousName = _fileName.ToString();
        var index = Services.ImageFilter(_previousName, 0) - 1;
        if (index < 0) return;

        var combo = FindTypeSelector(window);
        if (combo == 0 || SendMessage(combo, CbGetDroppedState, 0, 0) != 0 ||
            SendMessage(combo, CbGetCurSel, 0, 0) == index) return;
        if (SendMessage(combo, CbSetCurSel, index, 0) != index) return;
        var command = (CbnSelChange << 16) | (GetDlgCtrlID(combo) & 0xffff);
        SendMessage(GetParent(combo), WmCommand, command, combo);
    }

    private nint FindTypeSelector(nint window)
    {
        nint combo = 0;
        var className = new StringBuilder(128);
        EnumChildWindows(window, (child, _) =>
        {
            GetClassName(child, className, className.Capacity);
            if (!className.ToString().Contains("ComboBox", StringComparison.OrdinalIgnoreCase) ||
                SendMessage(child, CbGetCount, 0, 0) != 2 ||
                FindString(child, CbFindString, -1, _filters[0]) != 0 ||
                FindString(child, CbFindString, -1, _filters[2]) != 1) return true;
            combo = child;
            return false;
        }, 0);
        return combo;
    }

    private delegate bool Visit(nint child, nint data);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(nint window, Visit visit, nint data);
    [DllImport("user32.dll")] private static extern nint GetActiveWindow();
    [DllImport("user32.dll")] private static extern nint GetFocus();
    [DllImport("user32.dll")] private static extern nint GetParent(nint window);
    [DllImport("user32.dll")] private static extern bool IsChild(nint window, nint child);
    [DllImport("user32.dll")] private static extern int GetDlgCtrlID(nint window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(nint window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint window, StringBuilder text, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder text, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);
    [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
    private static extern nint FindString(nint window, int message, nint start, string text);
}
