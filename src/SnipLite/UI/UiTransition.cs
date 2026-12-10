using System.Runtime.InteropServices;

namespace SnipLite;

/// <summary>Runs short visual transitions on the owning WinForms UI thread.</summary>
internal sealed class UiTransition : IDisposable
{
    private const uint GetClientAreaAnimation = 0x1042;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private Action<float>? _frame;
    private long _started;
    private int _duration;

    internal UiTransition() => _timer.Tick += (_, _) => Tick();

    internal static bool Enabled => !SystemInformation.HighContrast
        && SystemParametersInfo(GetClientAreaAnimation, 0, out var enabled, 0) && enabled;

    internal void Start(int duration, Action<float> frame)
    {
        Stop();
        if (!Enabled || duration <= 0)
        {
            frame(1);
            return;
        }
        _frame = frame;
        _started = Environment.TickCount64;
        _duration = duration;
        frame(0);
        if (_frame is not null) _timer.Start();
    }

    private void Tick()
    {
        var frame = _frame;
        if (frame is null) return;
        var progress = Math.Min(1f, (Environment.TickCount64 - _started) / (float)_duration);
        if (progress == 1) Stop();
        var remaining = 1 - progress;
        frame(1 - remaining * remaining * remaining);
    }

    internal void Stop()
    {
        _timer.Stop();
        _frame = null;
    }

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint parameter,
        [MarshalAs(UnmanagedType.Bool)] out bool value, uint flags);
}
