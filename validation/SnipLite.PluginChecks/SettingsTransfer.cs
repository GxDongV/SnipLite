using System.Text.Json;
using SnipLite;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void SettingsTransfer()
    {
        var previous = LanguageService.CurrentLanguage;
        var folder = Directory.CreateTempSubdirectory("SnipLite-transfer-");
        try
        {
            var active = Path.Combine(folder.FullName, "custom", "current.json");
            var export = Path.Combine(folder.FullName, "迁移 配置.json");
            var invalid = Path.Combine(folder.FullName, "invalid.json");
            var location = AppSettings.FilePath;
            var original = new AppSettings
            {
                DisplayLanguage = "en-US", CaptureHotkey = Keys.Control | Keys.F8, PinHotkey = Keys.F10,
                ShowCrosshair = false, StartWithWindows = true, StartAsAdministrator = true,
                ShowShortcutHints = false, MagnifierHints = false, TrayShortcutHints = false,
                ShowToast = false, QuickSaveToast = false, PinToast = false, HotkeyConflictToast = false,
                AutoBackup = false, SaveDirectory = folder.FullName, QuickSaveDirectory = Path.Combine(folder.FullName, "missing"),
                HiddenToolbarButtons = ["capture"], InterfaceFontSize = 12
            };
            var local = new AppSettings { DisplayLanguage = "zh-CN", AutoBackup = false, QuickSaveDirectory = folder.FullName };
            AppSettings Read(string path) => local.ReadImportAsync(path, CancellationToken.None).GetAwaiter().GetResult();
            local.SaveTo(active);
            var old = File.ReadAllText(active);
            original.ExportConfigurationAsync(export, active, CancellationToken.None).GetAwaiter().GetResult();
            var json = File.ReadAllText(export);
            Check(File.ReadAllText(active) == old && AppSettings.FilePath == location, "export leaves current configuration and location alone");
            Check(!json.Contains("IgnoreFilePaths") && !json.Contains("HotkeyErrors"), "obsolete and runtime values excluded");
            Check(AppSettings.LoadFrom(export).CaptureHotkey == original.CaptureHotkey, "export uses the existing settings format");
            try
            {
                original.ExportConfigurationAsync(active, active, CancellationToken.None).GetAwaiter().GetResult();
                throw new InvalidOperationException("export overwrote the active profile");
            }
            catch (IOException) { }
            using (var cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                try
                {
                    local.ExportConfigurationAsync(export, active, cancelled.Token).GetAwaiter().GetResult();
                    throw new InvalidOperationException("cancelled export succeeded");
                }
                catch (OperationCanceledException) { }
                try
                {
                    local.ReadImportAsync(export, cancelled.Token).GetAwaiter().GetResult();
                    throw new InvalidOperationException("cancelled import succeeded");
                }
                catch (OperationCanceledException) { }
            }
            original.SaveTo(invalid + ".bak");
            foreach (var bad in new[] { "null", "[]", "{", "{}", """{"name":"a plugin"}""",
                """{"CaptureHotkey":1,"PinHotkey":2,"PinCloseMouse":null}""",
                """{"CaptureHotkey":1,"PinHotkey":2,"ShowToast":"wrong"}""",
                """{"CaptureHotkey":1,"CaptureHotkey":3,"PinHotkey":2}""" })
            {
                File.WriteAllText(invalid, bad);
                try { Read(invalid); throw new InvalidOperationException("accepted invalid configuration " + bad); }
                catch (JsonException) { }
            }
            var incoming = Read(export);
            File.WriteAllText(invalid, """{"CaptureHotkey":112,"PinHotkey":114,"CaptureShortcutHints":false,"MagnifierHints":false,"PinMenuShortcuts":false,"QuickSaveToast":false}""");
            var legacy = Read(invalid);
            Check(legacy.ShowToast && !legacy.QuickSaveToast && legacy.SaveAsToast && legacy.HotkeyConflictToast,
                "old quick-save choice leaves other notification defaults intact");
            Check(legacy.ShowShortcutHints && !legacy.Hints.Capture && !legacy.Hints.Magnifier && !legacy.Hints.Pin
                && legacy.Hints.Toolbar && legacy.Hints.Tray && legacy.Hints.Recognition && legacy.Hints.Plugin,
                "legacy profiles keep independent hint choices and default new options to on");
            Check(local.CaptureHotkey == Keys.F1 && File.ReadAllText(active) == old && File.ReadAllText(export) == json,
                "preparing or cancelling an import changes neither profile");
            using var form = new PreferencesForm(local);
            LoadPreferences(form);
            form.SelectSubPage(0, 1);
            var applied = 0;
            form.Applied += () =>
            {
                applied++;
                Check(AppSettings.LoadFrom(active).CaptureHotkey == original.CaptureHotkey &&
                    HotkeyDefinitions.GlobalBindings(local)[nameof(local.PinHotkey)] == original.PinHotkey,
                    "disk and live hotkeys are ready before notifying the tray");
            };
            Check(Descendants(form).OfType<FluentButton>().Count(b => b.Text is "导入配置" or "导出配置" or "更改位置") == 3,
                "separate import, export and location actions");
            using (File.Open(active, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                try { form.ApplyImportedSettings(incoming, active); throw new InvalidOperationException("locked profile overwritten"); }
                catch (IOException) { }
            }
            Check(applied == 0 && local.CaptureHotkey == Keys.F1 && File.ReadAllText(active) == old,
                "write failure keeps live settings and disk intact");
            form.ApplyImportedSettings(incoming, active);
            Application.DoEvents();
            Check(!local.ShowShortcutHints && local.CaptureShortcutHints && !local.MagnifierHints && !local.TrayShortcutHints
                && !AppSettings.LoadFrom(active).Hints.Toolbar, "import preserves master and per-surface choices");
            Check(applied == 1 && LanguageService.CurrentLanguage == "en-US" &&
                Descendants(form).OfType<FluentButton>().Any(b => b.Text == "Export settings"),
                "one application refreshes the settings language and controls");
            Check(local.SaveDirectory == folder.FullName && local.QuickSaveDirectory == folder.FullName &&
                !local.StartWithWindows && !local.StartAsAdministrator, "valid output folder imported, local paths and OS registration retained");
            Check(local.HiddenToolbarButtons.Contains("capture") && !local.ShowCrosshair &&
                local.CaptureHotkey == original.CaptureHotkey && local.PinHotkey == original.PinHotkey,
                "existing object receives the incoming settings");
            Check(File.ReadAllText(active + ".before-import.bak") == old, "prior settings backed up even without automatic backup");
            local.JpegQuality = 81;
            local.SaveTo(active);
            var reloaded = AppSettings.LoadFrom(active);
            Check(!reloaded.ShowToast && !reloaded.QuickSaveToast && !reloaded.PinToast && !reloaded.HotkeyConflictToast
                && reloaded.SaveAsToast && reloaded.ErrorToast, "notification choices survive export, import and restart");
            Check(reloaded.JpegQuality == 81 && reloaded.CaptureHotkey == original.CaptureHotkey &&
                reloaded.DisplayLanguage == original.DisplayLanguage && reloaded.PinHotkey == original.PinHotkey,
                "a later save and restart retain imported settings");
            Check(File.ReadAllText(export) == json && AppSettings.FilePath == location &&
                !folder.EnumerateFiles("*.tmp", SearchOption.AllDirectories).Any(), "source and location unchanged, no leftover staging files");
        }
        finally
        {
            LanguageService.Configure(previous);
            folder.Delete(recursive: true);
        }
    }
}
