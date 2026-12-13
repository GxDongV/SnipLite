using System.Runtime.InteropServices;
using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendEditorMessage(nint hwnd, int message, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint QueryIme(nint hwnd, int message, int request, [In, Out] int[] data);

    [DllImport("user32.dll")]
    private static extern bool GetCaretPos(out Point position);

    [DllImport("imm32.dll")]
    private static extern nint ImmGetContext(nint hwnd);

    [DllImport("imm32.dll")]
    private static extern bool ImmGetCandidateWindow(nint context, int index, [In, Out] int[] data);

    [DllImport("imm32.dll")]
    private static extern bool ImmReleaseContext(nint hwnd, nint context);

    private static void ImePositioning()
    {
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        var preset = new Rectangle(screen.Left + 70, screen.Top + 55, 520, 350);
        var settings = new AppSettings { DetectWindows = false, DetectElements = false, ShowCrosshair = false };
        using var capture = new CaptureForm(screen, CaptureMode.Snip, settings, preset);
        capture.Show();
        Application.DoEvents();
        void Call(string name, params object[] args) => typeof(CaptureForm).GetMethod(name, CaptureMembers)!.Invoke(capture, args);
        Call("Command", "text");
        var start = new Point(165, 150);
        Call("BeginText", start);
        var sink = capture.Controls.OfType<ImeSink>().Single();
        using var graphics = capture.CreateGraphics();
        var scale = new SizeF(1, 1);
        void Compose(string value, int offset) => typeof(ImeSink).GetMethod("SetComposition", CaptureMembers)!.Invoke(sink, [value, offset]);

        void Verify(string text, int index, int offset, bool current = true)
        {
            var caret = TextEditLayout.Caret(graphics, sink.Font, text, start, scale, index);
            var expected = capture.PointToScreen(caret.Location);
            int[] info = [36, offset, 0, 0, 0, 0, 0, 0, 0];
            Check(QueryIme(sink.Handle, 0x288, 6, info) != 0 && new Point(info[2], info[3]) == expected &&
                info[4] == caret.Height && Rectangle.FromLTRB(info[5], info[6], info[7], info[8]) == preset,
                $"composition offset {offset} reports screen position {expected}, height and selection, got {string.Join(',', info)}");
            if (!current) return;
            Check(sink.Focused && GetCaretPos(out var native) && sink.PointToScreen(native) == expected,
                $"native caret matches overlay at {expected}");
            var context = ImmGetContext(sink.Handle);
            if (context == 0) return;
            try
            {
                var data = new int[8];
                Check(ImmGetCandidateWindow(context, 0, data) && data[1] == 0x80 &&
                    sink.PointToScreen(new Point(data[2], data[3])) == expected + new Size(0, caret.Height) &&
                    sink.RectangleToScreen(Rectangle.FromLTRB(data[4], data[5], data[6], data[7])) == capture.RectangleToScreen(caret),
                    $"candidate position below text at {expected}, got {string.Join(',', data)}");
            }
            finally { ImmReleaseContext(sink.Handle, context); }
        }

        Verify("", 0, 0);
        SendEditorMessage(sink.Handle, 0x102, 'a', 1); // WM_CHAR
        Application.DoEvents();
        Verify("a", 1, 0);
        SendEditorMessage(sink.Handle, 0x100, (int)Keys.Left, 1);
        SendEditorMessage(sink.Handle, 0x101, (int)Keys.Left, 1);
        Verify("a", 0, 0);
        SendEditorMessage(sink.Handle, 0x100, (int)Keys.Right, 1);
        SendEditorMessage(sink.Handle, 0x101, (int)Keys.Right, 1);
        Verify("a", 1, 0);
        capture.Focus();
        sink.Focus();
        Verify("a", 1, 0);
        SendEditorMessage(sink.Handle, 0x10d, 0, 0); // WM_IME_STARTCOMPOSITION
        Verify("a", 1, 0);
        SendEditorMessage(sink.Handle, 0x10e, 0, 0);
        Verify("a", 1, 0);
        sink.Text = "abc\r\n文字";
        sink.Select(sink.Text.Length, 0);
        Call("RefreshText");
        Verify(sink.Text, sink.Text.Length, 0);
        Compose("pinyin", 6);
        Verify(sink.Text + "pinyin", sink.Text.Length + 6, 6);
        Verify(sink.Text + "pinyin", sink.Text.Length, 0, false);
        Compose("pinyin", 2);
        Verify(sink.Text + "pinyin", sink.Text.Length + 2, 2);
        Check(QueryIme(sink.Handle, 0x288, 6, [36, 7, 0, 0, 0, 0, 0, 0, 0]) == 0, "reject offset past composition");
        Check(QueryIme(sink.Handle, 0x288, 6, [4]) == 0, "reject undersized character buffer");
        Compose("", 0);
        sink.Select(1, 2);
        Compose("zh", 2);
        Verify("azh\r\n文字", 3, 2);
        Compose("", 0);
        Call("CommitText");
        var shape = (TextShape)typeof(CaptureForm).GetField("_activeText", CaptureMembers)!.GetValue(capture)!;
        shape.Scale = scale = new SizeF(1.4f, 1.6f);
        Call("EditText", shape, start);
        sink = capture.Controls.OfType<ImeSink>().Single();
        Verify(shape.Text, 0, 0);
        Call("PlaceTextCaret", new Point(start.X + 300, start.Y + 2), false);
        Verify(shape.Text, 3, 0);
        Call("CancelText");
        Check(sink.IsDisposed, "ending edit releases IME control");

        // An off-screen window exercises secondary-monitor coordinates even on one display.
        using var secondary = new Form { StartPosition = FormStartPosition.Manual,
            Location = new Point(-10000, -10000), ShowInTaskbar = false };
        using var other = new ImeSink(_ => Rectangle.Empty) { Multiline = true, BorderStyle = BorderStyle.None, Size = new Size(1, 1) };
        secondary.Controls.Add(other);
        secondary.Show();
        other.Focus();
        other.UpdatePosition(new Rectangle(20, 25, 1, 36), secondary.ClientRectangle);
        var position = new int[9];
        position[0] = 36;
        var origin = secondary.PointToScreen(new Point(20, 25));
        Check(QueryIme(other.Handle, 0x288, 6, position) != 0 && origin.X < 0 && origin.Y < 0 &&
            new Point(position[2], position[3]) == origin && position[4] == 36, "negative screen coordinates are preserved");
    }
}
