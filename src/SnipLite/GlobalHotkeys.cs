namespace SnipLite;

// Own the Windows registrations for the lifetime of the resident process, including
// when the preferences window or the entire feature process is closed.
internal sealed class GlobalHotkeys : IDisposable
{
    internal const string Occupied = "已被其他程序占用";
    private static readonly int[] RetryAt = [5000, 30000, 60000];
    private readonly HotkeyHost _host = new();
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly Action<string, Keys> _dispatch;
    private readonly Dictionary<string, int> _active = new();
    private readonly Dictionary<string, (long Start, int Attempt)> _pending = new();
    private Dictionary<string, Keys> _requested = new();
    private readonly Dictionary<string, string> _errors = new();
    internal IReadOnlyDictionary<string, Keys> Requested => _requested;
    internal IReadOnlyDictionary<string, string> Errors => _errors;
    internal event Action? Rechecked;

    internal GlobalHotkeys(Action<string, Keys> dispatch)
    {
        _dispatch = dispatch;
        _timer.Tick += (_, _) => Retry(Environment.TickCount64);
    }

    internal void Apply(Dictionary<string, Keys> keys)
    {
        if (HotkeyDefinitions.SameBindings(_requested, keys)) return;
        // Release all changed keys first so swapping two bindings also works.
        HashSet<Keys> released = [];
        foreach (var (id, old) in _requested)
        {
            if (keys.TryGetValue(id, out var key) && old == key) continue;
            if (_active.Remove(id, out var handle))
            {
                _host.Unregister(handle);
                released.Add(old);
            }
            _pending.Remove(id);
            _errors.Remove(id);
        }
        _requested = new(keys);
        foreach (var (id, binding) in keys)
        {
            // An unchanged plugin binding can become available when its previous owner changes.
            if (_active.ContainsKey(id) || (_errors.ContainsKey(id) && !released.Contains(binding))) continue;
            if (!Register(id, binding) && _errors[id] == Occupied)
                _pending.TryAdd(id, (Environment.TickCount64, 0));
        }
        AppLog.Write($"Global hotkeys: active={_active.Count} failed={_errors.Count}", debug: true);
        Schedule();
    }

    private bool Register(string id, Keys binding)
    {
        if (_host.TryRegister(binding, id, () => _dispatch(id, binding), out var handle, out var error))
        {
            _active.Add(id, handle);
            _pending.Remove(id);
            if (_errors.Remove(id)) AppLog.Write($"Global hotkey recovered: command={id} binding={HotkeyDefinitions.Format(binding)}");
            return true;
        }
        _errors[id] = error.NativeErrorCode == HotkeyHost.ErrorHotkeyAlreadyRegistered ? Occupied : error.Message;
        if (_errors[id] != Occupied) _pending.Remove(id);
        return false;
    }

    internal void Recheck()
    {
        foreach (var id in _errors.Keys.ToArray()) Register(id, _requested[id]);
        Schedule();
        Rechecked?.Invoke();
    }

    internal void Retry(long now)
    {
        foreach (var (id, retry) in _pending.ToArray())
        {
            if (now < retry.Start + RetryAt[retry.Attempt] || Register(id, _requested[id])) continue;
            var next = retry.Attempt + 1;
            if (next >= RetryAt.Length || _errors[id] != Occupied) _pending.Remove(id);
            else _pending[id] = (retry.Start, next);
        }
        Schedule();
        Rechecked?.Invoke();
    }

    private void Schedule()
    {
        _timer.Stop();
        if (_pending.Count == 0) return;
        var due = _pending.Values.Min(retry => retry.Start + RetryAt[retry.Attempt]);
        _timer.Interval = (int)Math.Max(1, due - Environment.TickCount64);
        _timer.Start();
    }

    public void Dispose()
    {
        _timer.Dispose();
        _host.Dispose();
    }
}
