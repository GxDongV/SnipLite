using SnipLite.Plugin.Abstractions;

namespace SnipLite.Plugins;

internal static class PluginUi
{
    public static string Text(string english, string chinese, string? traditional = null) =>
        new PluginText(english, chinese, traditional).Get(Localization.LanguageService.CurrentLanguage);

    public static CancellationTokenRegistration CloseOnCancellation(Form form, CancellationToken token)
    {
        form.Shown += (_, _) => { if (token.IsCancellationRequested) form.Close(); };
        return token.Register(() =>
        {
            try
            {
                if (form.IsHandleCreated && !form.IsDisposed)
                {
                    if (form.InvokeRequired) form.BeginInvoke(() => { if (!form.IsDisposed) form.Close(); });
                    else form.Close();
                }
            }
            catch (InvalidOperationException) { }
        });
    }
}

internal sealed class PluginHostServices(AppSettings settings, Action<PluginImage, bool> publish) : IPluginHost, IPluginSettingsUi, IPluginIconUi, IPluginVisualSettingsUi
{
    private const long MaxRegionPixels = 16_000_000;
    private readonly List<Form> _screenshotOverlays = [];
    public string Language => Localization.LanguageService.CurrentLanguage;
    public bool ShowShortcutHints => settings.Hints.Plugin;
    internal Rectangle? PendingSelection { get; set; }
    private readonly HashSet<PluginImagePreview> _results = [];
    internal bool ShowingResult => _results.Count != 0;
    internal event Action? ResultClosed;

    public Task<Rectangle?> SelectRegionAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (PendingSelection is Rectangle selection)
        {
            PendingSelection = null;
            return Task.FromResult<Rectangle?>(selection);
        }
        using var form = new CaptureForm(SystemInformation.VirtualScreen, CaptureMode.PluginRegion, settings, showFrozenCursor: false);
        using var registration = PluginUi.CloseOnCancellation(form, cancellationToken);
        var result = form.ShowDialog() == DialogResult.OK ? form.SelectedPluginRegion : null;
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(result);
    }

    internal static string? RegionSelectionError(Rectangle region)
    {
        if (region.Width < 64 || region.Height < 80)
            return PluginUi.Text("Select at least 64 × 80 pixels.", "请至少选择 64 × 80 像素的区域。", "請至少選取 64 × 80 像素的區域。");
        if ((long)region.Width * region.Height > MaxRegionPixels)
            return PluginUi.Text("Select up to 16 megapixels.", "选区不能超过 1600 万像素。", "選區不能超過 1600 萬像素。");
        return null;
    }

    public async Task<PluginImage?> SelectImageAsync(CancellationToken cancellationToken)
    {
        var bounds = await SelectRegionAsync(cancellationToken);
        // Let DWM remove the selector before reading the live desktop.
        await Task.Delay(100, cancellationToken);
        return bounds is Rectangle region ? new PluginImage(CaptureRegion(region), region) : null;
    }

    public Bitmap CaptureRegion(Rectangle physicalBounds)
    {
        if (physicalBounds.Width < 32 || physicalBounds.Height < 32 || (long)physicalBounds.Width * physicalBounds.Height > MaxRegionPixels ||
            !SystemInformation.VirtualScreen.Contains(physicalBounds)) throw new ArgumentOutOfRangeException(nameof(physicalBounds), "Capture region must fit on the desktop and within 16 megapixels.");
        return ScreenCapture.Capture(physicalBounds);
    }

    internal event Action? ScreenshotRequested;

    private PluginManager? _manager;
    internal IReadOnlyList<(string Id, string Title, Image? Icon)> ImageButtons { get; private set; } = [];
    internal event Action? ImageButtonsChanged;
    internal event Action? ShortcutHintsChanged;
    private (bool Toolbar, bool Recognition) _previewHints = (settings.Hints.Toolbar, settings.Hints.Recognition);

    internal void RefreshShortcutHints()
    {
        var next = (settings.Hints.Toolbar, settings.Hints.Recognition);
        if (next == _previewHints) return;
        _previewHints = next;
        ShortcutHintsChanged?.Invoke();
    }

    internal void RefreshImageButtons(PluginManager manager)
    {
        _manager = manager;
        var next = manager.Commands
            .Where(c => c.ExecuteOnImage != null && settings.ImageToolbarPlugins.Contains(c.Id))
            .Select(c => (c.Id, c.Title.Get(Language), c.Icon)).ToArray();
        if (ImageButtons.SequenceEqual(next)) return;
        ImageButtons = next;
        ImageButtonsChanged?.Invoke();
    }

    internal Task ExecuteImageCommandAsync(string id, Func<PluginImage> snapshot) =>
        _manager != null && settings.ImageToolbarPlugins.Contains(id)
            ? _manager.ExecuteAsync(id, snapshot: snapshot) : Task.CompletedTask;

    internal void PublishPinEdit(CaptureResult result)
    {
        using var image = new PluginImage(result.Image, result.Bounds);
        if (result.Action == CaptureAction.QuickSave)
        {
            var path = Services.SaveCaptureFile(image.Image, settings, settings.QuickSaveDirectory);
            Toast.Show(ToastKind.QuickSave, UiText.T("已保存：") + Path.GetFileName(path));
        }
        else publish(image, result.Action == CaptureAction.Pin);
    }

    internal PluginImagePreview CreatePreview(PluginImage image, string? fileName = null)
    {
        var preview = new PluginImagePreview(image, settings, publish, this, fileName);
        preview.ScreenshotRequested += () => ScreenshotRequested?.Invoke();
        return preview;
    }

    public Task PreviewImageAsync(PluginImage image, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Public plugin callers keep their bitmap and may dispose it when this task returns.
        ShowOwnedResult(new PluginImage((Bitmap)image.Image.Clone(), image.SourceBounds));
        return Task.CompletedTask;
    }

    // Capture providers transfer their completed bitmap directly, even for very long images.
    internal void ShowOwnedResult(PluginImage image)
    {
        PluginImagePreview? form = null;
        try
        {
            form = CreatePreview(image);
            _results.Add(form);
            form.Disposed += (_, _) =>
            {
                _results.Remove(form);
                image.Dispose();
                ResultClosed?.Invoke();
            };
            form.Show();
        }
        catch
        {
            if (form == null) image.Dispose();
            else form.Dispose();
            throw;
        }
    }

    internal void CloseResults()
    {
        foreach (var form in _results.ToArray()) form.Close();
    }

    public void StyleWindow(Form form)
    {
        form.Icon = AppIcon.Window;
        void Apply()
        {
            if (form.IsDisposed) return;
            AppTheme.Apply(form);
            if (form.IsHandleCreated) AppTheme.ApplyWindow(form);
        }
        form.HandleCreated += (_, _) => Apply();
        form.Disposed += (_, _) => AppTheme.Changed -= Apply;
        AppTheme.Changed += Apply;
        Apply();
    }

    public void KeepVisibleDuringScreenshot(Form form)
    {
        if (_screenshotOverlays.Contains(form)) return;
        _screenshotOverlays.Add(form);
        form.Disposed += (_, _) => _screenshotOverlays.Remove(form);
    }

    public Button CreateChoiceButton(string[] options, int selectedIndex, Action<int> onChange) =>
        FluentChooser.CreatePluginChoice(options, selectedIndex, onChange);

    private sealed class SettingsWindow : FluentWindow
    {
        public SettingsWindow() { StartPosition = FormStartPosition.CenterParent; }
    }

    public Form CreateSettingsWindow(string title) => new SettingsWindow { Text = title };

    public Control CreatePreviewGrid(string[] labels, int selected, Action<int, Graphics, Rectangle, int> draw,
        Action<int> changed) => new FluentPreviewGrid(labels, selected, draw, changed);

    public void StyleSettingsWindow(Form form)
    {
        var font = InterfaceTypography.FromSettings(settings).CreateSettingsFont();
        form.Disposed += (_, _) => font.Dispose();
        form.Font = font;
        form.AutoScaleMode = AutoScaleMode.Dpi;
        var preferred = new Size(960, 680);
        var minimum = new Size(640, 420);
        form.Load += (_, _) => FluentSettingsLayout.SizeWindow(form, preferred, minimum, initial: true);
        form.DpiChanged += (_, _) => form.BeginInvoke(() =>
        {
            if (!form.IsDisposed) FluentSettingsLayout.SizeWindow(form, preferred, minimum, initial: false);
        });
        StyleWindow(form);
    }

    public Control CreateSettingsNavigation((string Title, string Icon, Control Page)[] pages) =>
        FluentSettingsLayout.Navigation(pages);

    public Control CreateSettingRow(string label, Control field) => FluentSettingsLayout.Row(label, field);
    public Control CreateSettingInput(TextBoxBase editor) => new FluentInputFrame(editor);
    public Button CreateSettingsButton(string text) => new FluentButton
    {
        Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(14, 6, 14, 6)
    };
    public CheckBox CreateSettingsToggle(bool value) => new FluentToggle { Checked = value };

    public bool TryDrawIcon(Graphics graphics, string icon, RectangleF bounds, Color color)
    {
        if (!FluentIcons.HasIcon(icon)) return false;
        FluentIcons.Draw(graphics, icon, bounds, color);
        return true;
    }

    public Task<string> SaveCaptureFrameAsync(Bitmap frame)
    {
        var folder = settings.SaveDirectory;
        return Task.Run(() =>
        {
            var path = Services.SaveCaptureFile(frame, settings, folder, playSound: false);
            AutoSavedCaptures.Record(path);
            return path;
        });
    }

    internal void ShowScreenshot(CaptureForm screenshot)
    {
        screenshot.IsCompanionWindowActive = IsScreenshotOverlayActive;
        screenshot.Activated += (_, _) => screenshot.BeginInvoke(() =>
        {
            if (!screenshot.IsDisposed && screenshot.ContainsFocus) RaiseScreenshotOverlays();
        });
        screenshot.Shown += (_, _) => RaiseScreenshotOverlays();
        screenshot.Show();
    }

    private bool IsScreenshotOverlayActive()
    {
        for (var window = Win32.GetForegroundWindow(); window != 0; window = Win32.GetWindow(window, Win32.GW_OWNER))
        {
            if (_screenshotOverlays.Any(form => form.Visible && form.IsHandleCreated && form.Handle == window)) return true;
        }
        return false;
    }

    internal void RaiseScreenshotOverlays()
    {
        foreach (var form in _screenshotOverlays)
        {
            if (!form.Visible || !form.IsHandleCreated) continue;
            Win32.SetWindowPos(form.Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0,
                Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        }
    }

    public void Log(string message, Exception? exception = null) => AppLog.Write(message, exception);
}
