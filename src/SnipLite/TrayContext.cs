using SnipLite.Plugins;
using SnipLite.Plugin.Abstractions;

namespace SnipLite;

internal sealed class TrayContext : ApplicationContext
{
    private readonly AppSettings _settings;
    private TrayMenu? _menu;
    // This host probes candidate shortcuts only while preferences is open.
    // Only ResidentContext registers global commands.
    private HotkeyHost? _keyProbe;
    private readonly ThemeMonitor _themeMonitor = new();
    private readonly Localization.LanguageMonitor _languageMonitor;
    private readonly CaptureHistory _history = new(CaptureHistory.DefaultFolder);
    private readonly System.Windows.Forms.Timer _idleCleanup = new();
    private readonly SynchronizationContext _ui;
    private readonly PluginManager _plugins;
    private readonly PluginHostServices _pluginHost;
    private readonly CancellationTokenSource _imageLifetime = new();
    private readonly Dictionary<string, PluginImagePreview> _images = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _loadingImages = new(StringComparer.OrdinalIgnoreCase);
    private bool _exiting;
    private CaptureForm? _overlay;
    private PreferencesForm? _prefs;
    private bool _editingHotkey;
    private string _hotkeySignature = "";
    private string _menuSignature = "";
    private uint? _lastPasteSequence;

    private readonly CoreLink _link;
    private readonly System.Windows.Forms.Timer _sleep = new();
    private SessionHistory? _snapshot;
    private int _lastCommand;
    private bool _awaitingSleep;
    private Lazy<SessionHistory.State>? _restoring;

    public TrayContext(CoreLink link)
    {
        _link = link;
        _settings = AppSettings.Load();
        Localization.LanguageService.Configure(_settings.DisplayLanguage);
        _pluginHost = new PluginHostServices(_settings, (image, pin) => HandleResult(new CaptureResult
        {
            Image = image.Image.PixelFormat == System.Drawing.Imaging.PixelFormat.Format32bppArgb
                ? image.Image.Clone(new Rectangle(Point.Empty, image.Image.Size), image.Image.PixelFormat)
                : new Bitmap(image.Image),
            Bounds = image.SourceBounds ?? new Rectangle(Point.Empty, image.Image.Size),
            Action = pin ? CaptureAction.Pin : CaptureAction.Copy
        }));
        _plugins = new PluginManager(_pluginHost, () => !_exiting && _overlay is not { IsDisposed: false, Visible: true });
        _pluginHost.ScreenshotRequested += () =>
        {
            if (!_editingHotkey) StartCapture(CaptureMode.Snip);
        };
        _plugins.DiscoverBundled(BundledScrollPlugin.CacheRoot);
        _plugins.DiscoverInstalled();
        _plugins.Changed += PluginsChanged;
        _plugins.CommandFinished += ScheduleCleanup;
        _pluginHost.ResultClosed += ScheduleCleanup;
        AppTheme.Changed += RefreshTheme;
        ApplySettings(notifyCore: false);
        _languageMonitor = new Localization.LanguageMonitor(ApplySettings);
        _languageMonitor.Start();
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _idleCleanup.Tick += CleanIdleMemory;
        SimdOcr.EngineReleased += OnEngineReleased;
        PinForm.LastPinClosed += ScheduleCleanup;
        ScheduleCleanup();
        _sleep.Tick += PrepareSleep;
        _ui.Post(async _ =>
        {
            try { await _link.ReceiveAsync(message => _ui.Post(_ => Receive(message), null)); }
            catch (Exception error) { AppLog.Write("Feature connection closed", error); }
            finally { StopWorker(); }
        }, null);
    }

    private void Receive(CoreMessage message)
    {
        if (_exiting) return;
        switch (message.Kind)
        {
            case "begin":
                if (message.Value is { } name)
                {
                    // An F1 followed by Esc does not need to read any saved PNG bytes.
                    _restoring = new Lazy<SessionHistory.State>(() =>
                    {
                        using var saved = SessionHistory.Open(name);
                        return saved.Read();
                    });
                }
                return;
            case "stop": StopWorker(); return;
            case "stay":
                _snapshot?.Dispose();
                _snapshot = null;
                _awaitingSleep = false;
                ArmSleep();
                return;
            case "errors":
                _settings.HotkeyErrors.Clear();
                foreach (var pair in message.Errors!) _settings.HotkeyErrors[pair.Key] = pair.Value;
                _settings.RegisteredMouseThroughHotkey = _settings.HotkeysEnabled && !_editingHotkey &&
                    !_settings.HotkeyErrors.ContainsKey(nameof(AppSettings.MouseThroughHotkey))
                    ? _settings.MouseThroughHotkey : Keys.None;
                return;
        }

        _lastCommand = message.Sequence;
        ArmSleep();
        switch (message.Kind)
        {
            case "warm": break;
            case "trayClick":
                if (message.Value == "none") break;
                if (TrayCommand.ClickActions(_settings, _plugins).Any(action => action.Id == message.Value))
                    RunCommand(message.Value!);
                else Toast.Show(UiText.T("托盘操作不可用，请在首选项中重新选择。"));
                break;
            case "menu":
                EnsureHistory();
                var position = message.Value?.Split(',') is [var sx, var sy] &&
                    int.TryParse(sx, out int x) && int.TryParse(sy, out int y) ? new Point(x, y) : Cursor.Position;
                if (_menu is { } menu)
                {
                    menu.ShowAt(position);
                    if (menu.Visible) Win32.SetForegroundWindow(menu.Handle);
                }
                break;
            case "image": OpenImage(message.Value!); break;
            case "prefs":
                int.TryParse(message.Value, out var tab);
                ShowPreferences(Math.Clamp(tab, 0, PreferencesForm.HistoryTab));
                break;
            default: RunCommand(message.Kind); break;
        }
    }

    private void EnsureHistory()
    {
        if (_restoring is null) return;
        var state = _restoring.Value;
        _restoring = null;
        _history.Restore(state.Captures, _settings.HistoryImageLimit);
        PinForm.RestoreHistory(state, _settings.PinHistoryLimit);
        _lastPasteSequence = state.Sequence;
        _link.Send(new("restored"));
    }

    private void ArmSleep()
    {
        if (_exiting || _awaitingSleep) return;
        _sleep.Stop();
        _sleep.Interval = _settings.KeepResponsive ? 30_000 : 12_000;
        _sleep.Start();
    }

    private async void PrepareSleep(object? sender, EventArgs e)
    {
        _sleep.Stop();
        if (_exiting || _awaitingSleep) return;
        if (_prefs != null || _overlay != null || _plugins.IsRunning || PinForm.OpenCount != 0 ||
            _loadingImages.Count != 0 || _images.Count != 0 || SimdOcr.IsBusy || _editingHotkey ||
            Application.OpenForms.Count != 0 || _menu?.Visible == true)
        {
            ArmSleep();
            return;
        }

        _awaitingSleep = true;
        var sequence = _lastCommand;
        try
        {
            if (_restoring is not null)
            {
                // A capture was canceled without touching history. Reuse the existing section.
                _link.Send(new("sleep", "unchanged", sequence));
                return;
            }
            var state = PinForm.Snapshot(_history, _lastPasteSequence);
            if (state.Pins.Length != 0 || state.Captures.Length != 0 || state.Group != 1 || state.Sequence.HasValue)
                _snapshot = await Task.Run(() => SessionHistory.Save(state));
            if (!_exiting) _link.Send(new("sleep", _snapshot?.Name, sequence));
        }
        catch (Exception error)
        {
            AppLog.Write("Cannot preserve session history", error);
            _awaitingSleep = false;
            ArmSleep();
        }
    }

    private async void OpenImage(string path)
    {
        if (_exiting || !_loadingImages.Add(path)) return;
        var token = _imageLifetime.Token;
        PluginImage? input = null;
        PluginImagePreview? window = null;
        try
        {
            while (_overlay is { Visible: true } || _plugins.IsRunning) await Task.Delay(150, token);
            if (_images.TryGetValue(path, out var existing))
            {
                existing.RestoreAndActivate();
                return;
            }
            input = new PluginImage(await Task.Run(() => ImageOpen.Load(path), token));
            token.ThrowIfCancellationRequested();
            while (_overlay is { Visible: true } || _plugins.IsRunning) await Task.Delay(150, token);
            window = _pluginHost.CreatePreview(input, Path.GetFileName(path));
            _images.Add(path, window);
            window.Disposed += (_, _) =>
            {
                _images.Remove(path);
                ScheduleCleanup();
                input.Dispose();
            };
            window.Show();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { input?.Dispose(); }
        catch (Exception ex)
        {
            window?.Dispose();
            input?.Dispose();
            AppLog.Write("Cannot open image.", ex);
            if (!_exiting) MessageBox.Show(PluginUi.Text("Cannot open image", "无法打开图片", "無法開啟圖片") +
                $" — {Path.GetFileName(path)}\n{ex.Message}", "SnipLite", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _loadingImages.Remove(path);
            if (_images.Count == 0) ScheduleCleanup();
        }
    }

    private TrayMenu BuildMenu() => TrayMenu.Create(_settings, _plugins, RunCommand);

    private void RunCommand(string id)
    {
        switch (id)
        {
            case "capture" or nameof(AppSettings.CaptureHotkey): StartCapture(CaptureMode.Snip); break;
            case "copy" or nameof(AppSettings.CopyCaptureHotkey): StartCapture(CaptureMode.QuickCopy); break;
            case "custom" or nameof(AppSettings.CustomCaptureHotkey): CustomCapture(); break;
            case "pin" or nameof(AppSettings.PinHotkey): PasteFromClipboard(); break;
            case "togglePins" or nameof(AppSettings.TogglePinsHotkey): PinForm.ToggleAll(); break;
            case nameof(AppSettings.MouseThroughHotkey): PinForm.ToggleMouseThroughActive(); break;
            case "mouse": PinForm.RestoreMouseInput(); break;
            case "group" or nameof(AppSettings.SwitchGroupHotkey): EnsureHistory(); PinForm.SwitchGroup(); break;
            case "restore": PinForm.RestoreLast(_settings, _pluginHost); break;
            case "closePins": PinForm.CloseAll(); break;
            case "history": ShowPreferences(PreferencesForm.HistoryTab); break;
            case "keys": _settings.HotkeysEnabled = !_settings.HotkeysEnabled; _settings.Save(); ApplySettings(); break;
            case "ocr" or nameof(AppSettings.OcrHotkey): StartCapture(CaptureMode.Ocr); break;
            case "quickOcr" or nameof(AppSettings.QuickOcrHotkey): StartCapture(CaptureMode.QuickOcr); break;
            case "translate" or nameof(AppSettings.TranslationHotkey): StartCapture(CaptureMode.Translation); break;
            case "qr" or nameof(AppSettings.QrHotkey): StartCapture(CaptureMode.Qr); break;
            case "preferences": ShowPreferences(0); break;
            case "plugins": ShowPreferences(PreferencesForm.PluginsTab); break;
            case "help": ShowPreferences(7); break;
            case "restart": Restart(); break;
            case "exit": Exit(); break;
            default: _ = _plugins.ExecuteAsync(id); break;
        }
    }

    private void ShowPreferences(int tab)
    {
        if (_prefs is { IsDisposed: false })
        {
            _prefs.RestoreAndActivate();
            if (tab == PreferencesForm.HistoryTab) _prefs.SelectSubPage(tab, 0);
            else _prefs.SelectTab(tab);
            return;
        }
        EnsureHistory();
        _prefs = new PreferencesForm(_settings, tab, _plugins, history: _history);
        _prefs.HistoryPin = (image, bounds) => PinImage(image, bounds);
        _prefs.HistoryPreview = (image, bounds) => _pluginHost.ShowOwnedResult(new PluginImage(image, bounds));
        _prefs.PluginRestartRequested += () => Restart(PreferencesForm.PluginsTab);
        _prefs.AdministratorRestartReady += Exit;
        _prefs.Applied += ApplySettings;
        _prefs.HotkeyAvailable = (_keyProbe ??= new HotkeyHost()).CanRegister;
        _prefs.HotkeyEditing += editing => { _editingHotkey = editing; _hotkeySignature = ""; ApplyHotkeys(); };
        _prefs.FormClosed += (_, _) => { _prefs = null; _editingHotkey = false; _hotkeySignature = ""; ApplyHotkeys(); };
        _prefs.Disposed += (_, _) => ScheduleCleanup();
        _prefs.Show();
    }
    private void ApplySettings() => ApplySettings(notifyCore: true);

    private void ApplySettings(bool notifyCore)
    {
        Localization.LanguageService.Configure(_settings.DisplayLanguage);
        Toast.Notifications = _settings.ShowToast; AppLog.Level = _settings.LogLevel;
        if (notifyCore) _link.Send(new("settings"));
        var visibility = System.Text.Json.JsonSerializer.Serialize(_settings.TrayMenuVisibility);
        var signature = $"{_settings.EnhancedTrayMenu}|{visibility}|{Localization.LanguageService.CurrentLanguage}|"
            + $"{_settings.InterfaceFont}|{_settings.InterfaceFontSize}|"
            + string.Join(',', HotkeyDefinitions.Items.Select(item => typeof(AppSettings).GetProperty(item.Name)!.GetValue(_settings)));
        if (_menuSignature != signature)
        {
            var oldMenu = _menu; _menu = BuildMenu(); _menuSignature = signature;
            // Wait until ToolStrip's closing stack has unwound before disposal.
            if (oldMenu is not null) SynchronizationContext.Current?.Post(_ => oldMenu.Dispose(), null);
        }
        _history.Trim(_settings.HistoryImageLimit);
        PinForm.TrimHistory(_settings.PinHistoryLimit);
        PinForm.ApplySettingsToAll(); _overlay?.Invalidate(); ApplyHotkeys();
    }
    private void ApplyHotkeys()
    {
        var signature = $"{_settings.HotkeysEnabled}|{_editingHotkey}|" + string.Join(',', HotkeyDefinitions.Items.Select(item => typeof(AppSettings).GetProperty(item.Name)!.GetValue(_settings)))
            + "|" + string.Join(',', _plugins.Commands.Select(c => $"{c.Id}:{_plugins.Hotkey(c.Id)}"));
        if (signature == _hotkeySignature) return;
        _hotkeySignature = signature;
        var keys = HotkeyDefinitions.GlobalBindings(_settings);
        if (_settings.HotkeysEnabled)
            foreach (var command in _plugins.Commands)
            {
                var key = _plugins.Hotkey(command.Id);
                if (key != Keys.None) keys.Add(command.Id, key);
            }
        if (_editingHotkey) keys.Clear();
        _link.Send(new("keys", Bindings: keys));
    }

    internal static string TrayTip(AppSettings settings)
    {
        var tip = Localization.LanguageService.Format("SnipLite {0} | {1} 截图 | {2} 贴图", AppInfo.Version,
            HotkeyDefinitions.Format(settings.CaptureHotkey), HotkeyDefinitions.Format(settings.PinHotkey));
        return tip[..Math.Min(tip.Length, 63)];
    }

    private void PluginsChanged()
    {
        _menuSignature = _hotkeySignature = ""; ApplySettings();
    }
    private void CustomCapture()
    {
        using var dialog = new CaptureRegionForm(_settings);
        if (dialog.ShowDialog() != DialogResult.OK) return;
        var bounds = Rectangle.Intersect(dialog.RegionBounds, SystemInformation.VirtualScreen);
        if (bounds.Width < 1 || bounds.Height < 1) { Toast.Error(UiText.T("区域不在屏幕范围内")); return; }
        StartCapture(CaptureMode.Snip, preset: bounds, selectionRatio: dialog.SelectedRatio);
    }
    private void StartCapture(CaptureMode mode, Rectangle? preset = null, Size selectionRatio = default)
    {
        if (_plugins.BlocksScreenshots || _exiting)
        {
            AppLog.Write($"Capture skipped: mode={mode} pluginRunning={_plugins.IsRunning} exiting={_exiting}", debug: true);
            return;
        }
        if (_overlay is { IsDisposed: false, Visible: true })
        {
            _overlay.Activate();
            _pluginHost.RaiseScreenshotOverlays();
            return;
        }
        _overlay?.Dispose();
        try
        {
            IReadOnlyList<RegisteredPluginCommand> commands = _plugins.IsRunning ? [] : _plugins.Commands;
            var overlay = new CaptureForm(SystemInformation.VirtualScreen, mode, _settings, preset, showFrozenCursor: !_plugins.IsRunning, selectionRatio: selectionRatio)
            {
                PluginButtons = commands.Select(c => (c.Id, c.Title.Get(_pluginHost.Language), c.Icon)).ToArray(),
                ScreenshotPluginIds = commands.Where(c => c.ExecuteInScreenshot is not null).Select(c => c.Id).ToHashSet()
            }; _overlay = overlay;
            overlay.ScreenshotPluginRequested += async id =>
            {
                if (_exiting || _plugins.IsRunning) return;
                await _plugins.ExecuteFromScreenshotAsync(overlay, id);
            };
            overlay.PluginRequested += async (id, bounds) =>
            {
                if (!_exiting) await _plugins.ExecuteFromSelectionAsync(id, bounds, _pluginHost);
            };
            overlay.OutputRequested += HandleResult;
            overlay.SavedAs += (image, bounds) =>
            {
                EnsureHistory();
                RecordCapture(image, bounds, null);
                _prefs?.RefreshCaptureHistory();
            };
            overlay.FormClosed += (_, _) => { if (ReferenceEquals(_overlay, overlay)) _overlay = null; };
            overlay.Disposed += (_, _) => ScheduleCleanup();
            _pluginHost.ShowScreenshot(overlay);
        }
        catch (Exception ex) { _overlay?.Dispose(); _overlay = null; Program.Report(ex); }
    }
    private void RecordCapture(Bitmap image, Rectangle bounds, byte[]? encoded)
    {
        try { _history.Add(image, bounds, _settings.HistoryImageLimit, encoded); }
        catch (Exception ex) { AppLog.Write("截屏历史记录失败", ex); }
    }

    private bool HandleResult(CaptureResult result)
    {
        var transferred = false;
        try
        {
            EnsureHistory();
            string message;
            var copied = false;
            byte[]? encoded = null;
            try
            {
                if (result.Action == CaptureAction.Pin)
                {
                    encoded = PinImage(result.Image, result.Bounds);
                    transferred = true;
                    message = UiText.T("贴图");
                }
                else if (result.Action == CaptureAction.QuickSave)
                {
                    var path = Services.SaveCaptureFile(result.Image, _settings, _settings.QuickSaveDirectory);
                    message = UiText.T("已保存：") + Path.GetFileName(path);
                }
                else if (result.Action == CaptureAction.Copy)
                {
                    encoded = Services.CopyImageCore(result.Image, _settings.CaptureBitmapClipboard, _settings,
                        keepPng: !_settings.AutoSave && _settings.HistoryImageLimit > 0);
                    copied = true;
                    message = Localization.LanguageService.Format("已复制  {0} × {1}", result.Image.Width, result.Image.Height);
                }
                else return false;
            }
            catch (Exception ex)
            {
                AppLog.Write("截图输出失败", ex);
                Toast.Error(UiText.T("截图输出失败：") + ex.Message);
                return false;
            }

            // Copying produces new clipboard content. Only F3 consumes it, including across worker sleep.
            if (copied) _lastPasteSequence = null;
            if (_settings.AutoSave)
            {
                try
                {
                    var path = Services.SaveCaptureFile(result.Image, _settings, _settings.SaveDirectory, playSound: !copied);
                    if (!AutoSavedCaptures.Record(path, result.Bounds))
                        RecordCapture(result.Image, result.Bounds, encoded);
                }
                catch (Exception ex)
                {
                    AppLog.Write("自动保存失败", ex);
                    RecordCapture(result.Image, result.Bounds, encoded);
                    _prefs?.RefreshCaptureHistory();
                    Toast.Error(message + Environment.NewLine + UiText.T("自动保存") + " · " + UiText.T("保存失败：") + ex.Message);
                    return true;
                }
            }
            else RecordCapture(result.Image, result.Bounds, encoded);
            _prefs?.RefreshCaptureHistory();
            if (copied || result.Action == CaptureAction.QuickSave && _settings.QuickSaveToast) Toast.Show(message);
            return true;
        }
        finally { if (!transferred) result.Image.Dispose(); }
    }
    private byte[]? PinImage(Bitmap image, Rectangle? bounds = null, bool stagger = false)
    {
        Point? point = _settings.PinAtCapturePosition && bounds is Rectangle r ? new Point(r.X + r.Width / 2, r.Y + r.Height / 2) : null;
        var pin = new PinForm(image, point, _settings.PinOpacityPercent, _settings, _pluginHost);
        if (stagger) pin.ShowBesideExisting(); else pin.Show();
        return pin.HistoryPng;
    }
    private void PasteFromClipboard()
    {
        if (TryPinActiveCapture(_overlay)) return;
        EnsureHistory();
        if (PinForm.RestoreHidden()) return;
        var sequence = GetClipboardSequenceNumber();
        var newClipboard = _lastPasteSequence != sequence;
        try
        {
            if (newClipboard)
            {
                var image = Services.ClipboardImage();
                if (image is null && _settings.TextToImage)
                    image = TextImageRenderer.FromClipboard(Clipboard.GetDataObject(), _settings);
                if (image is not null)
                {
                    PinImage(image, stagger: true);
                    _lastPasteSequence = sequence;
                    return;
                }
            }
            if (PinForm.RestoreLast(_settings, _pluginHost)) return;
            if (PinForm.ActivateExisting()) return;
            Toast.Show(UiText.T("剪贴板中没有可贴出的内容，也没有可恢复的贴图"));
        }
        catch (Exception ex) { AppLog.Write("贴图失败", ex); Toast.Error(UiText.T("贴图失败：") + ex.Message); }
    }

    internal static bool TryPinActiveCapture(CaptureForm? overlay)
    {
        if (overlay is not { IsDisposed: false, Visible: true }) return false;
        // An active capture owns the key even before a selection is complete.
        // Never paste old clipboard contents over the capture overlay.
        overlay.TryPinSelection();
        return true;
    }
    private void Restart(int preferencesTab = -1)
    {
        var arguments = preferencesTab < 0 ? "--wait-for-instance" : $"--wait-for-instance --prefs:{preferencesTab}";
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath) { Arguments = arguments, UseShellExecute = true });
        Exit();
    }
    private void Exit() => _link.Send(new("quit"));

    private async void StopWorker()
    {
        if (_exiting) return;
        _exiting = true;
        _imageLifetime.Cancel();
        _imageLifetime.Dispose();
        _pluginHost.ResultClosed -= ScheduleCleanup;
        _pluginHost.CloseResults();
        foreach (var window in _images.Values.ToArray()) window.Close();
        SimdOcr.EngineReleased -= OnEngineReleased;
        PinForm.LastPinClosed -= ScheduleCleanup;
        _idleCleanup.Dispose();
        _sleep.Dispose();
        _snapshot?.Dispose();
        _plugins.Cancel();
        await _plugins.WhenIdle;
        _plugins.Changed -= PluginsChanged;
        _plugins.CommandFinished -= ScheduleCleanup;
        _plugins.Dispose();
        AppTheme.Changed -= RefreshTheme;
        _themeMonitor.Dispose();
        _languageMonitor.Dispose();
        _menu?.Dispose();
        _overlay?.Close(); _prefs?.Close(); _keyProbe?.Dispose(); PinForm.CloseAllForExit(); ExitThread();
    }

    private void OnEngineReleased() => _ui.Post(_ => ScheduleCleanup(), null);

    // Coalesce a burst of captures. Collect only after the closing stack and
    // deferred WinForms disposals have unwound, never in the hotkey/close path.
    private void ScheduleCleanup()
    {
        if (_exiting) return;
        ArmSleep();
        _idleCleanup.Stop();
        _idleCleanup.Interval = _settings.KeepResponsive ? 12_000 : 3_000;
        _idleCleanup.Start();
    }

    private void CleanIdleMemory(object? sender, EventArgs e)
    {
        _idleCleanup.Stop();
        if (_exiting || _plugins.IsRunning || SimdOcr.IsBusy || _overlay is not null || _prefs is not null ||
            _images.Count > 0 || _pluginHost.ShowingResult || _loadingImages.Count > 0 || PinForm.AnyVisible) return;
        if (_menu?.Visible == true)
        {
            ScheduleCleanup();
            return;
        }
        // Only the early cleanup is needed while warm. Sustained idle ends this process.
        ReleaseIdleMemory();
    }

    internal static void ReleaseIdleMemory()
    {
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        // Return unused Windows heap blocks after image and UI resources are gone.
        // This is best effort and leaves live pages and working-set limits alone.
        const int heapOptimizeResources = 3;
        var options = new HeapOptimization { Version = 1 };
        _ = HeapSetInformation(IntPtr.Zero, heapOptimizeResources, ref options, 8);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct HeapOptimization
    {
        public uint Version;
        public uint Flags;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool HeapSetInformation(IntPtr heap, int informationClass,
        ref HeapOptimization information, nuint length);

    internal static void CleanAutoSaves(AppSettings settings)
    {
        var mode = settings.AutoSaveRetention;
        if (!settings.AutoSave || mode == AutoSaveRetentionMode.KeepAll) return;
        var folder = settings.SaveDirectory;
        var limit = mode == AutoSaveRetentionMode.Count ? settings.AutoSaveKeepCount : settings.AutoSaveKeepDays;
        _ = Task.Run(() => AutoSavedCaptures.Clean(folder, mode, limit, DateTime.UtcNow));
    }

    private void RefreshTheme() => _overlay?.Invalidate();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
}
