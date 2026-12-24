using System.Diagnostics;
using System.IO.Pipes;
using SnipLite;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void HotkeyConflicts()
    {
        var language = LanguageService.CurrentLanguage;
        var log = AppLog.Level;
        try
        {
            AppLog.Level = "Off";
            LanguageService.Configure("zh-CN");
            RegistrationConflicts();
            ConflictRows();
            foreach (var mode in new[] { "exit", "timeout", "connect" }) CheckWorkerConnection(mode);
        }
        finally
        {
            AppLog.Level = log;
            LanguageService.Configure(language);
        }
    }

    private static void RegistrationConflicts()
    {
        using var owner = new HotkeyHost();
        using var hotkeys = new GlobalHotkeys((_, _) => { });
        var available = Enumerable.Range((int)Keys.F13, 12).Select(k => Keys.Control | Keys.Alt | (Keys)k)
            .Where(owner.CanRegister).Take(4).ToArray();
        Check(available.Length == 4, "four test hotkeys are available");
        var bindings = new Dictionary<string, Keys> { ["ocr"] = available[0], ["translate"] = available[1], ["capture"] = available[2] };
        Check(owner.TryRegister(available[0], "other1", () => { }, out var first, out _), "occupy first key");
        Check(owner.TryRegister(available[1], "other2", () => { }, out var second, out _), "occupy second key");
        hotkeys.Apply(bindings);
        var now = Environment.TickCount64;
        Check(hotkeys.Errors.Count == 2 && hotkeys.Errors.Values.All(v => v == GlobalHotkeys.Occupied)
            && !owner.CanRegister(available[2]), "two Windows conflicts leave the third registration working");
        var active = (Dictionary<string, int>)typeof(GlobalHotkeys).GetField("_active", CaptureMembers)!.GetValue(hotkeys)!;
        var original = active["capture"];
        owner.Unregister(first);
        hotkeys.Retry(now + 5100);
        Check(hotkeys.Errors.Keys.SequenceEqual(["translate"]) && !owner.CanRegister(available[0]), "only released key recovers at 5s");
        hotkeys.Retry(now + 30100);
        hotkeys.Retry(now + 60100);
        owner.Unregister(second);
        hotkeys.Retry(now + 120000);
        Check(hotkeys.Errors.ContainsKey("translate") && owner.CanRegister(available[1]), "automatic retries are bounded");
        hotkeys.Recheck();
        Check(hotkeys.Errors.Count == 0 && !owner.CanRegister(available[1]), "manual recheck restores a released shortcut");
        bindings["translate"] = available[3];
        hotkeys.Apply(bindings);
        Check(owner.CanRegister(available[1]) && !owner.CanRegister(available[3]) && active["capture"] == original,
            "editing one key preserves the other registration IDs");
        bindings["plugin"] = bindings["translate"];
        hotkeys.Apply(bindings);
        Check(hotkeys.Errors.ContainsKey("plugin"), "duplicate binding leaves the existing command registered");
        bindings["translate"] = available[1];
        hotkeys.Apply(bindings);
        Check(hotkeys.Errors.Count == 0 && active.ContainsKey("plugin") && !owner.CanRegister(available[3]),
            "changing the original command immediately clears the other row's warning");
        hotkeys.Apply([]);
        Check(available.All(owner.CanRegister) && hotkeys.Errors.Count == 0, "disabling hotkeys releases every key");
        foreach (var binding in bindings.Values) Check(owner.TryRegister(binding, "busy", () => { }, out _), "occupy test key");
        hotkeys.Apply(bindings);
        Check(hotkeys.Errors.Count == bindings.Count, "every key may be unavailable independently");
        hotkeys.Apply([]);
        owner.UnregisterAll();
        hotkeys.Retry(now + 240000);
        Check(available.All(owner.CanRegister), "disabled commands cannot return on a late retry");
    }

    private static void ConflictRows()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "hotkey-ui");
        Directory.CreateDirectory(folder);
        foreach (var mode in new[] { "light", "dark", "contrast" })
        {
            using var theme = AppTheme.Override(mode == "dark", highContrast: mode == "contrast");
            var settings = new AppSettings { DisplayLanguage = "zh-CN" };
            using var form = new PreferencesForm(settings, PreferencesForm.ControlTab)
                { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
            form.Show();
            Application.DoEvents();
            var rows = Descendants(form).OfType<FluentSettingRow>().ToArray();
            FluentSettingRow Row(Keys key) => rows.Single(r => r.Controls.OfType<HotkeyKeycaps>().Any(k => k.Text == HotkeyDefinitions.Format(key)));
            bool Alert(Keys key) => Row(key).Controls.OfType<Label>().Any(l => l.Visible &&
                l.AccessibleRole == AccessibleRole.Alert && l.ForeColor == AppTheme.Current.ErrorText && l.Text.Contains("已被占用"));
            var retry = Descendants(form).OfType<FluentButton>().Single(b => b.Text == "重新检测");
            settings.HotkeyErrors[nameof(settings.OcrHotkey)] = GlobalHotkeys.Occupied;
            settings.HotkeyErrors[nameof(settings.TranslationHotkey)] = GlobalHotkeys.Occupied;
            settings.RegisteredHotkeyCount = 3;
            form.RefreshHotkeyRows();
            Check(Alert(settings.OcrHotkey) && Alert(settings.TranslationHotkey) && !Alert(settings.CaptureHotkey),
                "late errors identify only the conflicting combinations");
            var lines = "文字识别  Ctrl+Alt+O · 已被占用，请更换快捷键\n截图翻译  Ctrl+Alt+T · 已被占用，请更换快捷键";
            using var notice = Toast.HotkeyWarning(lines, form.ShowHotkeyConflicts)!;
            Check(ReferenceEquals(notice, Toast.HotkeyWarning(lines, form.ShowHotkeyConflicts)), "same warning is not repeated");
            Check(notice.Controls.OfType<Label>().Single().Text == lines, "one warning lists both combinations");
            using (var image = new Bitmap(notice.Width, notice.Height))
            {
                notice.DrawToBitmap(image, notice.ClientRectangle);
                image.Save(Path.Combine(folder, $"{mode}-notice.png"));
            }
            notice.Controls.OfType<FluentButton>().Single(b => b.Text == "前往设置").PerformClick();
            Application.DoEvents();
            Check(Row(settings.OcrHotkey).ContainsFocus, "settings action focuses the first conflicting binding");
            foreach (var size in new[] { form.Size, form.MinimumSize })
            {
                form.Size = size;
                Application.DoEvents();
                var row = Row(settings.OcrHotkey);
                Check(row.Controls.Cast<Control>().Where(c => c.Visible).All(c => row.ClientRectangle.Contains(c.Bounds)),
                    "conflict row fits the available width");
                using var image = new Bitmap(row.Width, row.Height);
                row.DrawToBitmap(image, row.ClientRectangle);
                image.Save(Path.Combine(folder, $"{mode}-row-{size.Width}.png"));
            }
            form.RecheckHotkeys += () =>
            {
                settings.HotkeyErrors.Clear();
                settings.RegisteredHotkeyCount = 5;
                form.RefreshHotkeyRows();
            };
            retry.PerformClick();
            Check(!Alert(settings.OcrHotkey) && !Alert(settings.TranslationHotkey) && retry.Enabled,
                "manual refresh clears stale warnings without rebuilding the page");
        }
    }

    private static int WorkerProbe(string mode, string name)
    {
        if (mode == "exit") return 42;
        if (mode == "timeout") { Thread.Sleep(1000); return 0; }
        using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut);
        client.Connect(3000);
        client.ReadByte();
        return 0;
    }

    private static void CheckWorkerConnection(string mode)
    {
        var name = CoreLink.PipeName(Guid.NewGuid());
        using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--worker-probe {mode} {name}")
            { UseShellExecute = false, CreateNoWindow = true })!;
        var task = ResidentContext.WaitForWorker(pipe, process, TimeSpan.FromMilliseconds(mode == "timeout" ? 150 : 5000));
        while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(2); }
        try
        {
            task.GetAwaiter().GetResult();
            Check(mode == "connect", "only the expected worker connects");
            pipe.WriteByte(1);
        }
        catch (EndOfStreamException ex) when (mode == "exit") { Check(ex.Message.Contains("0x0000002A"), "early exit preserves exit code"); }
        catch (TimeoutException) when (mode == "timeout") { Check(!process.HasExited, "connection timeout is distinct from exit"); }
        Check(process.WaitForExit(3000), "probe process ended");
    }
}
