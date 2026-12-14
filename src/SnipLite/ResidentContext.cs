using System.Diagnostics;
using System.IO.Pipes;
using SnipLite.Localization;

namespace SnipLite;

// The only owner of the single-instance mutex (Program), tray icon, image-open
// listener and global hotkeys. No plugin assembly or editor is initialized here.
internal sealed class ResidentContext : ApplicationContext
{
    private readonly HotkeyHost _hotkeys = new();
    private readonly NotifyIcon _icon = new();
    private readonly ThemeMonitor _theme = new();
    private readonly LanguageMonitor _language;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly System.Windows.Forms.Timer _cleanup = new() { Interval = 120_000 };
    private readonly Queue<CoreMessage> _commands = new();
    private AppSettings _settings;
    private CoreLink? _link;
    private SessionHistory? _history;
    private Process? _worker;
    private bool _closing, _quitting;
    private int _sequence;
    private Dictionary<string, Keys> _bindings = new();
    private readonly Dictionary<string, string> _errors = new();

    public ResidentContext(AppSettings settings, string[] args, string? imagePath)
    {
        _settings = settings;
        _language = new LanguageMonitor(RefreshIcon);
        _language.Start();
        AppTheme.Changed += RefreshIcon;
        RefreshIcon();
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) Dispatch(nameof(AppSettings.CaptureHotkey));
        };
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            var point = Cursor.Position;
            Dispatch("menu", $"{point.X},{point.Y}");
        };
        _icon.Visible = true;
        _cleanup.Tick += (_, _) =>
        {
            _cleanup.Stop();
            TrayContext.CleanAutoSaves(_settings);
        };
        _cleanup.Start();
        if (settings.RecoveryNotice is { } notice) Toast.Error(UiText.T(notice));

        var ui = SynchronizationContext.Current!;
        _ = ImageOpen.ListenAsync(path => ui.Post(_ => Dispatch("image", path), null), _lifetime.Token);
        ApplyBindings(HotkeyDefinitions.GlobalBindings(settings));
        if (imagePath != null) Dispatch("image", imagePath);
        if (args.Contains("--capture")) Dispatch(nameof(AppSettings.CaptureHotkey));
        if (args.Contains("--scroll-capture")) Dispatch(Plugins.BundledScrollPlugin.CaptureCommand);
        if (args.Contains("--menu")) Dispatch("menu");
        foreach (var arg in args.Where(a => a.StartsWith("--prefs", StringComparison.OrdinalIgnoreCase)))
            Dispatch("prefs", arg.Split(':').ElementAtOrDefault(1));
        // Only a configured plugin shortcut needs command discovery before first use.
        if (_worker is null && _settings.HotkeysEnabled && Plugins.PluginManager.HasSavedShortcuts())
            Dispatch("warm");
        ui.Post(_ => { if (_worker == null) TrayContext.ReleaseIdleMemory(); }, null);
    }

    private void RefreshIcon()
    {
        LanguageService.Configure(_settings.DisplayLanguage);
        AppLog.Level = _settings.LogLevel;
        Toast.Notifications = _settings.ShowToast;
        var previous = _icon.Icon;
        _icon.Icon = TrayIcons.Create(_settings);
        previous?.Dispose();
        _icon.Text = TrayContext.TrayTip(_settings);
    }

    private void ApplyBindings(Dictionary<string, Keys> keys)
    {
        if (_bindings.Count == keys.Count &&
            keys.All(k => _bindings.TryGetValue(k.Key, out var value) && k.Value == value))
            return;
        _bindings = keys;
        _hotkeys.UnregisterAll();
        _errors.Clear();
        foreach (var (id, binding) in keys)
        {
            if (_hotkeys.TryRegister(binding, id, () => Dispatch(id), out var error)) continue;
            _errors[id] = error.NativeErrorCode == HotkeyHost.ErrorHotkeyAlreadyRegistered
                ? "已被其他程序占用" : error.Message;
            var title = HotkeyDefinitions.Items.FirstOrDefault(item => item.Name == id).Label;
            Toast.Error($"{(title is null ? id : UiText.T(title))} {HotkeyDefinitions.Format(binding)} · {UiText.T(_errors[id])}");
        }
    }

    private void Dispatch(string command, string? value = null)
    {
        if (_quitting) return;
        _commands.Enqueue(new(command, value, ++_sequence));
        if (_worker is null) StartWorker();
        else if (!_closing) Flush();
    }

    private void Flush()
    {
        if (_link is null || _worker is null) return;
        CoreLink.AllowSetForegroundWindow(_worker.Id);
        while (_commands.TryDequeue(out var message)) _link.Send(message);
    }

    private async void StartWorker()
    {
        var id = Guid.NewGuid();
        try
        {
            using var pipe = new NamedPipeServerStream(CoreLink.PipeName(id), PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            var start = new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = false };
            start.ArgumentList.Add(CoreLink.WorkerArgument);
            start.ArgumentList.Add(id.ToString("N"));
            start.ArgumentList.Add(Environment.ProcessId.ToString());
            using var process = _worker = Process.Start(start) ?? throw new InvalidOperationException();
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                await pipe.WaitForConnectionAsync(timeout.Token);
            if (!CoreLink.GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var client) || client != process.Id)
                throw new InvalidDataException();
            using var link = _link = new CoreLink(pipe);
            link.Send(new("begin", _history?.Name));
            Flush();
            await link.ReceiveAsync(Receive);
            _link = null;
            _closing = true;
            await process.WaitForExitAsync();
            if (!_quitting && process.ExitCode != 0)
                Program.Report(new InvalidOperationException($"Feature process exited with code {process.ExitCode}"));
        }
        catch (Exception ex)
        {
            _commands.Clear();
            Program.Report(ex);
        }
        finally
        {
            _worker = null;
            _link = null;
            _closing = false;
            if (_quitting) Shutdown();
            else if (_commands.Count != 0) StartWorker();
            else
            {
                if (!_settings.HotkeysEnabled || _bindings.Count == 0)
                    ApplyBindings(HotkeyDefinitions.GlobalBindings(_settings));
                // Let the completed pipe and process callbacks unwind first.
                SynchronizationContext.Current!.Post(_ =>
                {
                    if (!_quitting && _worker == null) TrayContext.ReleaseIdleMemory();
                }, null);
            }
        }
    }

    private void Receive(CoreMessage message)
    {
        switch (message.Kind)
        {
            case "settings":
                _settings = AppSettings.Load();
                RefreshIcon();
                break;
            case "keys" when message.Bindings is { } keys:
                ApplyBindings(keys);
                _link!.Send(new("errors", Errors: new(_errors)));
                break;
            case "restored":
                _history?.Dispose();
                _history = null;
                break;
            case "sleep":
                // A hotkey sent while the snapshot was being created wins the race.
                if (message.Sequence != _sequence) { _link!.Send(new("stay")); break; }
                if (message.Value != "unchanged")
                {
                    try
                    {
                        var next = message.Value is null ? null : SessionHistory.Open(message.Value);
                        _history?.Dispose();
                        _history = next;
                    }
                    catch (Exception error)
                    {
                        AppLog.Write("Cannot acquire session history", error);
                        _link!.Send(new("stay"));
                        break;
                    }
                }
                _closing = true;
                _link!.Send(new("stop"));
                break;
            case "quit":
                _closing = _quitting = true;
                _link!.Send(new("stop"));
                break;
        }
    }

    private void Shutdown()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
        _cleanup.Dispose();
        _history?.Dispose();
        AppTheme.Changed -= RefreshIcon;
        _theme.Dispose();
        _language.Dispose();
        _hotkeys.Dispose();
        var image = _icon.Icon;
        _icon.Visible = false;
        _icon.Dispose();
        image?.Dispose();
        ExitThread();
    }
}
