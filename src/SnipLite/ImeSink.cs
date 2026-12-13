using System.Runtime.InteropServices;
using System.Text;

namespace SnipLite;

/// <summary>
/// A 1x1 edit control that exists only to receive keyboard and IME input for the
/// text tool. A normal TextBox has to paint an opaque background, which is what
/// made the old text tool show a dark box over the screenshot. Here the
/// composition string is taken away from the control and handed to the overlay,
/// which draws the glyphs, the caret and the composition inline.
/// </summary>
internal sealed class ImeSink(Func<int, Rectangle> characterBounds) : TextBox
{
    private const int WM_IME_STARTCOMPOSITION = 0x010D;
    private const int WM_IME_ENDCOMPOSITION = 0x010E;
    private const int WM_IME_COMPOSITION = 0x010F;
    private const int WM_IME_SETCONTEXT = 0x0281;
    private const int WM_IME_NOTIFY = 0x0282;
    private const int WM_IME_REQUEST = 0x0288;
    private const int IMR_QUERYCHARPOSITION = 6;
    private const int IMN_OPENCANDIDATE = 5;
    private const int WM_SETFOCUS = 7;
    private const int WM_INPUTLANGCHANGE = 0x0051;
    private const int CFS_POINT = 2;
    private const int CFS_EXCLUDE = 0x80;

    private const int ISC_SHOWUICOMPOSITIONWINDOW = unchecked((int)0x80000000);

    private const int GCS_COMPSTR = 0x0008;
    private const int GCS_CURSORPOS = 0x0080;
    private const int GCS_RESULTSTR = 0x0800;

    [DllImport("imm32.dll")]
    private static extern IntPtr ImmGetContext(IntPtr hWnd);

    [DllImport("imm32.dll")]
    private static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr himc);

    [DllImport("imm32.dll", CharSet = CharSet.Unicode)]
    private static extern int ImmGetCompositionStringW(IntPtr himc, int index, byte[]? buffer, int length);

    [StructLayout(LayoutKind.Sequential)]
    private struct CompositionForm
    {
        public int Style;
        public Point Position;
        public Win32.RECT Area;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CandidateForm
    {
        public int Index, Style;
        public Point Position;
        public Win32.RECT Area;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CharacterPosition
    {
        public int Size, Offset;
        public Point Position;
        public int LineHeight;
        public Win32.RECT Document;
    }

    [DllImport("user32.dll")]
    private static extern bool SetCaretPos(int x, int y);

    [DllImport("imm32.dll")]
    private static extern bool ImmSetCompositionWindow(nint context, in CompositionForm form);

    [DllImport("imm32.dll")]
    private static extern bool ImmSetCandidateWindow(nint context, in CandidateForm form);

    private Rectangle _caret;
    private Rectangle _document;
    private bool _positioning;

    internal void UpdatePosition(Rectangle caret, Rectangle document)
    {
        var changed = _caret != caret || _document != document;
        _caret = caret;
        _document = document;
        Location = caret.Location;
        PositionIme(changed);
    }

    private void PositionIme(bool updateWindows, int candidates = 1)
    {
        if (_positioning || _caret.IsEmpty || !Focused) return;
        _positioning = true;
        try
        {
            // A native EDIT too small for a line parks its caret at (-20000, -20000).
            SetCaretPos(0, 0);
            if (!updateWindows) return;
            var window = Handle;
            var context = ImmGetContext(window);
            if (context == 0) return;
            try
            {
                // IMM window forms are relative to the child at the painted caret.
                var line = new Rectangle(Point.Empty, _caret.Size);
                ImmSetCompositionWindow(context, new CompositionForm { Style = CFS_POINT });
                var candidate = new CandidateForm
                {
                    Style = CFS_EXCLUDE,
                    Position = new Point(0, line.Bottom),
                    Area = new Win32.RECT(line)
                };
                for (var i = 0; i < 4; i++)
                {
                    if ((candidates & (1 << i)) == 0) continue;
                    candidate.Index = i;
                    ImmSetCandidateWindow(context, candidate);
                }
            }
            finally { ImmReleaseContext(window, context); }
        }
        finally { _positioning = false; }
    }

    private bool QueryCharacter(nint address)
    {
        if (address == 0 || Parent is not { } editor || _caret.IsEmpty ||
            Marshal.ReadInt32(address) < Marshal.SizeOf<CharacterPosition>()) return false;
        var query = Marshal.PtrToStructure<CharacterPosition>(address);
        if ((uint)query.Offset > Composition.Length) return false;
        var bounds = query.Offset == CompositionCaret ? _caret : characterBounds(query.Offset);
        // IMR_QUERYCHARPOSITION, unlike IMM window forms, requires screen pixels.
        query.Position = editor.PointToScreen(bounds.Location);
        query.LineHeight = bounds.Height;
        query.Document = new Win32.RECT(editor.RectangleToScreen(_document));
        Marshal.StructureToPtr(query, address, false);
        return true;
    }

    /// <summary>Text currently being composed by the IME (may be empty).</summary>
    public string Composition { get; private set; } = string.Empty;

    /// <summary>Caret offset inside <see cref="Composition"/>.</summary>
    public int CompositionCaret { get; private set; }

    public event Action? CompositionChanged;

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_IME_REQUEST when m.WParam == IMR_QUERYCHARPOSITION:
                m.Result = QueryCharacter(m.LParam) ? 1 : 0;
                return;

            case WM_IME_NOTIFY when m.WParam == IMN_OPENCANDIDATE:
                PositionIme(true, m.LParam == 0 ? 1 : (int)m.LParam);
                break;

            case WM_IME_SETCONTEXT:
                // Keep the IME from painting its own composition window; the
                // overlay renders the string inline at the caret instead.
                m.LParam = (IntPtr)(m.LParam.ToInt64() & ~(long)ISC_SHOWUICOMPOSITIONWINDOW);
                break;

            case WM_IME_STARTCOMPOSITION:
            case WM_IME_ENDCOMPOSITION:
                SetComposition(string.Empty, 0);
                break;

            case WM_IME_COMPOSITION:
                var flags = (int)m.LParam;

                if ((flags & GCS_RESULTSTR) != 0)
                {
                    // Let the control insert the finished string, then clear.
                    SetComposition(string.Empty, 0);
                    break;
                }

                if ((flags & (GCS_COMPSTR | GCS_CURSORPOS)) != 0)
                {
                    var (text, caret) = ReadComposition();

                    if (text.Length > 0)
                    {
                        SetComposition(text, caret);
                        return; // swallow: the overlay draws it
                    }

                    SetComposition(string.Empty, 0);
                }

                break;
        }

        base.WndProc(ref m);
        if (m.Msg is WM_SETFOCUS or WM_INPUTLANGCHANGE or WM_IME_STARTCOMPOSITION or WM_IME_ENDCOMPOSITION
            || m.Msg == WM_IME_SETCONTEXT && m.WParam != 0)
            PositionIme(true);
        else if (m.Msg == WM_IME_COMPOSITION)
            PositionIme(false);
    }

    private void SetComposition(string text, int caret)
    {
        if (Composition == text && CompositionCaret == caret) return;

        Composition = text;
        CompositionCaret = caret;
        CompositionChanged?.Invoke();
    }

    private (string Text, int Caret) ReadComposition()
    {
        var himc = ImmGetContext(Handle);
        if (himc == IntPtr.Zero) return (string.Empty, 0);

        try
        {
            var length = ImmGetCompositionStringW(himc, GCS_COMPSTR, null, 0);
            if (length <= 0) return (string.Empty, 0);

            var buffer = new byte[length];
            if (ImmGetCompositionStringW(himc, GCS_COMPSTR, buffer, length) <= 0)
                return (string.Empty, 0);

            var text = Encoding.Unicode.GetString(buffer).TrimEnd('\0');
            var caret = ImmGetCompositionStringW(himc, GCS_CURSORPOS, null, 0);

            return (text, Math.Clamp(caret, 0, text.Length));
        }
        finally
        {
            ImmReleaseContext(Handle, himc);
        }
    }
}
