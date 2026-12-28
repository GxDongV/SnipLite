using System.Diagnostics;
using System.IO.Pipes;
using SnipLite.Localization;

namespace SnipLite;

// The only owner of the single-instance mutex (Program), tray icon, image-open
// listener and global hotkeys. No plugin assembly or editor is initialized here.
internal sealed class ResidentContext : ApplicationContext
{
    private readonly GlobalHotkeys _hotkeys;
    private readonly ResidentTrayIcon _icon = new();
    private readonly ThemeMonitor _theme = new();
    private readonly LanguageMonitor _language;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly System.Windows.Forms.Timer _cleanup = new() { Interval = 120_000 };
    private readonly Queue<CoreMessage> _commands = new();
    private AppSettings _settings;
    private CoreLink? _link;
    private SessionHistory? _history;
    private Process? _worker;
    private Process? _stoppingWorker;
    private bool _closing, _quitting;
    private int _sequence;
    private readonly HashSet<(string Command, Keys Binding)> _notified = new();
    private Dictionary<string, string>? _pluginTitles;
    private int _keyRevision;
    private bool _recording;
    private Toast? _notice;

    public ResidentContext(AppSettings settings, string[] args, string? imagePath)
    {
        _settings = settings;
        _hotkeys = new GlobalHotkeys(HotkeyPressed);
        _hotkeys.Rechecked += ReportHotkeys;
        _language = new LanguageMonitor(RefreshIcon);
        _language.Start();
        AppTheme.Changed += RefreshIcon;
        _icon.LeftClicked += twice =>
        {
            var action = twice ? _settings.TrayDoubleClickAction : _settings.TrayClickAction;
            if (action != "none") Dispatch("trayClick", action);
        };
        _icon.MenuRequested += point => Dispatch("menu", $"{point.X},{point.Y}");
        RefreshIcon();
        _cleanup.Tick += (_, _) =>
        {
            _cleanup.Stop();
            TrayContext.CleanAutoSaves(_settings);
        };
        _cleanup.Start();
        if (settings.RecoveryNotice is { } notice) Toast.Error(UiText.T(notice));

        var ui = SynchronizationContext.Current!;
        _ = ImageOpen.ListenAsync(path => ui.Post(_ => Dispatch("image", path), null), _lifetime.Token);
        _hotkeys.Apply(HotkeyDefinitions.GlobalBindings(settings));
        ReportHotkeys();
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
        Toast.Configure(_settings);
        _icon.Update(TrayIcons.Create(_settings), TrayContext.TrayTip(_settings));
    }

    private void HotkeyPressed(string id, Keys binding)
    {
        // While recording, deliver already registered combinations to the editor
        // without giving up their ownership or invoking the corresponding action.
        if (_recording && _link != null) _link.Send(new("recordKey", ((int)binding).ToString()));
        else Dispatch(id);
    }

    private void ReportHotkeys()
    {
        _link?.Send(new("errors", Sequence: _keyRevision, Errors: new(_hotkeys.Errors)));
        if (!Toast.Allows(ToastKind.HotkeyConflict)) return;
        if (_notice is { IsDisposed: true }) _notice = null;
        var lines = new List<string>();
        var notify = false;
        foreach (var (id, error) in _hotkeys.Errors)
        {
            var binding = _hotkeys.Requested[id];
            notify |= _notified.Add((id, binding));
            var title = HotkeyDefinitions.Items.FirstOrDefault(item => item.Name == id).Label;
            var name = title is null ? _pluginTitles?.GetValueOrDefault(id) ?? id : UiText.T(title);
            var reason = error == GlobalHotkeys.Occupied ? UiText.T("已被占用，请更换快捷键") : error;
            lines.Add($"{name}  {HotkeyDefinitions.Format(binding)} · {reason}");
        }
        if (lines.Count == 0) _notice?.Close();
        else if (notify || _notice != null)
            _notice = Toast.HotkeyWarning(string.Join(Environment.NewLine, lines), () => Dispatch("hotkeySettings"));
    }

    private void Dispatch(string command, string? value = null)
    {
        if (_quitting) return;
        if (_stoppingWorker != null)
        {
            if (!_stoppingWorker.HasExited)
            {
                Toast.Error(UiText.T("功能进程连接超时，请重试。"));
                return;
            }
            _stoppingWorker.Dispose();
            _stoppingWorker = null;
        }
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
        try
        {
            using var pipe = await ConnectWorker();
            var process = _worker!;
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
            Program.Report(ex, ex switch
            {
                TimeoutException => UiText.T("功能进程连接超时，请重试。"),
                EndOfStreamException => UiText.T("功能进程在启动时退出，请查看日志。"),
                _ => null
            });
        }
        finally
        {
            _worker?.Dispose();
            _worker = null;
            _link = null;
            _recording = false;
            _keyRevision = 0;
            _closing = false;
            if (_quitting) Shutdown();
            else if (_commands.Count != 0) StartWorker();
            else
            {
                // Let the completed pipe and process callbacks unwind first.
                SynchronizationContext.Current!.Post(_ =>
                {
                    if (!_quitting && _worker == null) TrayContext.ReleaseIdleMemory();
                }, null);
            }
        }
    }

    private async Task<NamedPipeServerStream> ConnectWorker()
    {
        for (var attempt = 1; ; attempt++)
        {
            var id = Guid.NewGuid();
            var pipe = new NamedPipeServerStream(CoreLink.PipeName(id), PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            var clock = Stopwatch.StartNew();
            try
            {
                var start = new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = false };
                start.ArgumentList.Add(CoreLink.WorkerArgument);
                start.ArgumentList.Add(id.ToString("N"));
                start.ArgumentList.Add(Environment.ProcessId.ToString());
                _worker = Process.Start(start) ?? throw new InvalidOperationException();
                AppLog.Write($"Feature start: command={_commands.Peek().Kind} pid={_worker.Id} attempt={attempt}", debug: true);
                await WaitForWorker(pipe, _worker, TimeSpan.FromSeconds(10));
                AppLog.Write($"Feature connected: pid={_worker.Id} elapsed={clock.ElapsedMilliseconds}ms", debug: true);
                return pipe;
            }
            catch (Exception error)
            {
                pipe.Dispose();
                var process = _worker;
                AppLog.Write($"Feature startup failed: command={_commands.Peek().Kind} pid={process?.Id} attempt={attempt} " +
                    $"elapsed={clock.ElapsedMilliseconds}ms runtime={Environment.Version}", error);
                if (process == null) throw;
                // No command has been sent. Only stop our own unconnected child.
                if (!process.HasExited)
                {
                    try { process.Kill(); }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                    {
                        if (!process.HasExited) AppLog.Write("Cannot stop unconnected feature process", ex);
                    }
                    if (!process.HasExited)
                    {
                        using var stopping = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                        try { await process.WaitForExitAsync(stopping.Token); }
                        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
                        {
                            // Do not start a second child if Windows has not confirmed termination.
                            _stoppingWorker = process;
                            _worker = null;
                            throw new TimeoutException($"Feature process {process.Id} did not terminate.", error);
                        }
                    }
                }
                AppLog.Write($"Feature stopped before connection: pid={process.Id} exit=0x{process.ExitCode:X8}");
                if (attempt != 1 || _quitting || error is not (TimeoutException or EndOfStreamException)) throw;
                process.Dispose();
                _worker = null;
            }
        }
    }

    internal static async Task WaitForWorker(NamedPipeServerStream pipe, Process process, TimeSpan limit)
    {
        using var timeout = new CancellationTokenSource(limit);
        try
        {
            var connection = pipe.WaitForConnectionAsync(timeout.Token);
            var exit = process.WaitForExitAsync(timeout.Token);
            await Task.WhenAny(connection, exit);
            if (process.HasExited)
                throw new EndOfStreamException($"Feature process {process.Id} exited before connection, code 0x{process.ExitCode:X8}.");
            await connection;
            if (!CoreLink.GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var client) || client != process.Id)
                throw new InvalidDataException("Unexpected feature process ID.");
        }
        catch (OperationCanceledException ex) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"Feature process {process.Id} did not connect within {limit.TotalSeconds}s.", ex);
        }
        finally { timeout.Cancel(); }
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
                _keyRevision = message.Sequence;
                _pluginTitles = message.Titles;
                _hotkeys.Apply(keys);
                ReportHotkeys();
                break;
            case "recheckKeys":
                _hotkeys.Recheck();
                break;
            case "recording":
                _recording = message.Value == "on";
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
        _stoppingWorker?.Dispose();
        _notice?.Close();
        _hotkeys.Dispose();
        _icon.Dispose();
        ExitThread();
    }
}
