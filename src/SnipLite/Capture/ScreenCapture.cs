using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SnipLite;

internal static class ScreenCapture
{
    /// <summary>Copies a region in physical screen coordinates. The caller owns the returned bitmap.</summary>
    public static Bitmap Capture(Rectangle bounds, bool includeCursor = false)
    {
        var desktop = GetDC(0);
        if (desktop == 0) throw new Win32Exception(Marshal.GetLastWin32Error());

        try { return CaptureFromDc(desktop, bounds, includeCursor); }
        finally { ReleaseDC(0, desktop); }
    }

    internal static Bitmap CaptureFromDc(nint source, Rectangle bounds, bool includeCursor = false)
    {
        // A GDI+ bitmap's GetHdc uses a sentinel color that collides with real screen pixels.
        // Copy through a native bitmap so the transfer preserves every RGB value.
        var bitmap = CreateCompatibleBitmap(source, bounds.Width, bounds.Height);
        if (bitmap == 0) throw new Win32Exception(Marshal.GetLastWin32Error());

        try
        {
            var destination = CreateCompatibleDC(source);
            if (destination == 0) throw new Win32Exception(Marshal.GetLastWin32Error());

            try
            {
                var previous = SelectObject(destination, bitmap);
                if (previous == 0 || previous == -1) throw new Win32Exception(Marshal.GetLastWin32Error());

                try
                {
                    if (!BitBlt(destination, 0, 0, bounds.Width, bounds.Height, source, bounds.X, bounds.Y,
                        CopyPixelOperation.SourceCopy))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    if (includeCursor) Win32.DrawCursor(destination, bounds.Location);
                }
                finally { SelectObject(destination, previous); }
            }
            finally { DeleteDC(destination); }

            return Image.FromHbitmap(bitmap);
        }
        finally { DeleteObject(bitmap); }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint GetDC(nint window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint window, nint dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint CreateCompatibleBitmap(nint dc, int width, int height);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint CreateCompatibleDC(nint dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint SelectObject(nint dc, nint value);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool BitBlt(nint destination, int x, int y, int width, int height,
        nint source, int sourceX, int sourceY, CopyPixelOperation operation);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint dc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint value);
}
