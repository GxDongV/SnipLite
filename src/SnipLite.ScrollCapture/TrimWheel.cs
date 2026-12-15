namespace SnipLite.ScrollCapture;

/// <summary>One drag gesture. Measure full notches so finer wheel hardware doesn't accelerate sooner.</summary>
internal sealed class TrimWheel
{
    private const int WindowMs = 350;
    private const int MaxRowsPerSecond = 20_000;
    // Index by the number of earlier notches still inside the window.
    private static ReadOnlySpan<int> Steps => [1, 1, 3, 6, 10, 30, 60, 120, 220, 400, 650, 1000];
    private readonly Queue<long> _recent = new(Steps.Length);
    private int _direction;
    private int _remainder;
    private long _lastNotch;
    private double _budget;

    internal void Reset()
    {
        _recent.Clear();
        _direction = 0;
        _remainder = 0;
        _budget = 0;
    }

    internal int Advance(int delta, long now, int speedRange = int.MaxValue)
    {
        if (delta == 0) return 0;
        if (Math.Sign(delta) != _direction)
        {
            Reset();
            _direction = Math.Sign(delta);
        }

        _remainder += delta;
        int notches = _remainder / SystemInformation.MouseWheelScrollDelta;
        _remainder %= SystemInformation.MouseWheelScrollDelta;
        if (notches == 0) return 0;

        while (_recent.TryPeek(out long oldest) && now - oldest >= WindowMs)
            _recent.Dequeue();

        long elapsed = _recent.Count == 0 ? WindowMs : now - _lastNotch;
        _lastNotch = now;
        // Windows can combine multiple notches in one message. Apply each step in order.
        int requested = 0;
        int count = Math.Min(Math.Abs(notches), Steps.Length);
        for (int i = 0; i < count; i++)
        {
            if (_recent.Count == Steps.Length) _recent.Dequeue();
            requested += Steps[_recent.Count];
            _recent.Enqueue(now);
        }

        // Limit both bursts and continuous input without queuing motion.
        int limit = Math.Clamp(speedRange / 16, 1, Steps[^1]);
        double rate = Math.Clamp(speedRange * .75, 10, MaxRowsPerSecond);
        _budget = Math.Min(limit, _budget + elapsed * rate / 1000d);
        int rows = Math.Min((int)_budget, requested);
        _budget -= rows;
        return _direction * rows;
    }
}
