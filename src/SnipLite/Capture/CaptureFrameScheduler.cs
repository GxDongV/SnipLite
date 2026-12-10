using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SnipLite;

/// <summary>Wakes the capture UI at a single frame deadline.</summary>
internal sealed class CaptureFrameScheduler : IDisposable
{
    private const uint HighResolutionTimer = 2;
    private const uint TimerAccess = 0x00100002;
    private const int VerticalRefresh = 116;

    private readonly Control _owner;
    private readonly Action _frame;
    private readonly System.Windows.Forms.Timer _fallback = new();
    private WaitHandle? _timer;
    private RegisteredWaitHandle? _wait;
    private bool _nativeUnavailable;
    private long _deadline;
    private int _wakePosted;

    internal CaptureFrameScheduler(Control owner, Action frame)
    {
        _owner = owner;
        _frame = frame;
        _fallback.Tick += (_, _) => Wake();
    }

    internal bool Pending => _deadline != 0;

    // Preserve the display cadence when a paint or the UI queue takes longer than one interval.
    internal static long NextFrame(long previous, long period, long now) =>
        previous + (Math.Max(0, now - previous) / period + 1) * period;

    internal static long PeriodFor(string displayDevice)
    {
        var dc = CreateDisplayDc("DISPLAY", displayDevice, null, IntPtr.Zero);
        var rate = 0;
        if (dc != IntPtr.Zero)
        {
            try { rate = GetDeviceCaps(dc, VerticalRefresh); }
            finally { DeleteDC(dc); }
        }
        return (long)Math.Round(Stopwatch.Frequency / (double)(rate > 1 ? rate : 60));
    }

    internal void Schedule(long deadline)
    {
        if (_deadline == deadline || !_owner.IsHandleCreated) return;
        _deadline = deadline;
        Arm();
    }

    private void Arm()
    {
        var remaining = _deadline - Stopwatch.GetTimestamp();
        if (remaining <= 0)
        {
            PostWake();
            return;
        }
        if (!_nativeUnavailable && _timer is null) OpenTimer();
        if (_timer is not null)
        {
            var due = -Math.Max(1, (long)Math.Ceiling(remaining * (10_000_000d / Stopwatch.Frequency)));
            if (SetWaitableTimer(_timer.SafeWaitHandle, in due, 0, IntPtr.Zero, IntPtr.Zero, false)) return;
            CloseTimer();
            _nativeUnavailable = true;
        }
        _fallback.Interval = Math.Max(1, (int)Math.Ceiling(remaining * (1000d / Stopwatch.Frequency)));
        _fallback.Start();
    }

    private void OpenTimer()
    {
        var handle = CreateWaitableTimerEx(IntPtr.Zero, null, HighResolutionTimer, TimerAccess);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            _nativeUnavailable = true;
            return;
        }
        _timer = new NativeTimer(handle);
        _wait = ThreadPool.RegisterWaitForSingleObject(_timer, (_, _) => PostWake(), null, Timeout.Infinite, false);
    }

    private void PostWake()
    {
        if (Interlocked.Exchange(ref _wakePosted, 1) != 0) return;
        try { _owner.BeginInvoke(WakePosted); }
        catch (InvalidOperationException) { Volatile.Write(ref _wakePosted, 0); }
    }

    private void WakePosted()
    {
        Volatile.Write(ref _wakePosted, 0);
        Wake();
    }

    private void Wake()
    {
        if (_deadline == 0) return;
        _fallback.Stop();
        if (Stopwatch.GetTimestamp() < _deadline)
        {
            Arm();
            return;
        }
        _deadline = 0;
        _frame();
    }

    internal void Cancel()
    {
        _deadline = 0;
        _fallback.Stop();
        if (_timer is not null) CancelWaitableTimer(_timer.SafeWaitHandle);
    }

    private void CloseTimer()
    {
        _wait?.Unregister(null);
        _timer?.Dispose();
        _wait = null;
        _timer = null;
    }

    public void Dispose()
    {
        Cancel();
        CloseTimer();
        _fallback.Dispose();
    }

    private sealed class NativeTimer : WaitHandle
    {
        internal NativeTimer(SafeWaitHandle handle) => SafeWaitHandle = handle;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes, string? name, uint flags, uint access);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, in long due, int period,
        IntPtr completion, IntPtr state, [MarshalAs(UnmanagedType.Bool)] bool resume);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CancelWaitableTimer(SafeWaitHandle timer);

    [DllImport("gdi32.dll", EntryPoint = "CreateDCW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr CreateDisplayDc(string driver, string device, string? output, IntPtr mode);

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr dc, int index);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr dc);
}
