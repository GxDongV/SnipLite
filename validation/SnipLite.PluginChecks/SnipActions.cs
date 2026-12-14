using SnipLite;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void SnipActions()
    {
        LanguageService.Configure("zh-CN");
        var defaults = new AppSettings();
        Check(defaults.AfterSelection == SnipCompletion.CopyAndEdit && defaults.CopyCaptureHotkey == Keys.None,
            "preserve normal default and avoid registering a new shortcut");
        var file = Path.Combine(Path.GetTempPath(), $"snip-settings-{Guid.NewGuid():N}.json");
        try
        {
            foreach (var copy in new[] { false, true })
            foreach (var exit in new[] { false, true })
            {
                File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(new
                {
                    CopyAfterCapture = copy, CopyAndExitAfterCapture = exit, CopyCaptureHotkey = Keys.F8
                }));
                var s = AppSettings.LoadFrom(file);
                var expected = exit ? SnipCompletion.CopyAndExit : copy ? SnipCompletion.CopyAndEdit : SnipCompletion.Edit;
                Check(s.AfterSelection == expected && !(s.CopyAfterCapture && s.CopyAndExitAfterCapture),
                    "old flags resolve to a single choice");
                Check(HotkeyDefinitions.GlobalBindings(s)[nameof(s.CopyCaptureHotkey)] == Keys.F8 &&
                    TrayCommand.All(s, null).Single(c => c.Id == "copy") is { Key: Keys.F8, Title: HotkeyDefinitions.QuickCopyLabel },
                    "existing quick capture binding and tray command agree");
            }
            foreach (var choice in Enum.GetValues<SnipCompletion>())
            {
                var s = new AppSettings { AfterSelection = choice, AutoBackup = false };
                s.SaveTo(file);
                var saved = AppSettings.LoadFrom(file);
                Check(saved.AfterSelection == choice && !(saved.CopyAfterCapture && saved.CopyAndExitAfterCapture),
                    $"round-trip {choice}");
                saved.CopyFrom(defaults);
                Check(saved.AfterSelection == defaults.AfterSelection, "reset capture behavior");
            }
        }
        finally { File.Delete(file); }

        var screen = Screen.PrimaryScreen!.Bounds;
        foreach (var mode in new[] { CaptureMode.Snip, CaptureMode.QuickCopy })
        foreach (var choice in Enum.GetValues<SnipCompletion>())
        {
            var s = new AppSettings { AfterSelection = choice, DetectWindows = false, DetectElements = false,
                AutoMagnifier = false, ShowCrosshair = false, IgnoreInjectedCopy = false };
            int previews = 0;
            using var f = new CaptureForm(screen, mode, s)
            {
                CopyPreview = (image, _, _) =>
                {
                    Check(image.Size == screen.Size, "preview uses selected pixels");
                    previews++;
                }
            };
            var calls = 0;
            f.OutputRequested += result =>
            {
                using var image = result.Image;
                Check(result.Action == CaptureAction.Copy && result.Bounds.Size == image.Size, "exact copy output");
                return ++calls == 2;
            };
            _ = f.Handle;
            void Key(Keys key) => typeof(CaptureForm).GetMethod("ProcessCmdKey", CaptureMembers)!
                .Invoke(f, [Message.Create(f.Handle, 0, 0, 0), key]);
            Key(Keys.Control | Keys.A);
            if (mode == CaptureMode.Snip && choice != SnipCompletion.CopyAndExit)
            {
                Check(previews == (choice == SnipCompletion.CopyAndEdit ? 1 : 0), "preview only when requested");
                Check(calls == 0 && !f.IsDisposed, "edit mode stays open");
                continue;
            }
            Check(previews == 0, "quick copy never duplicates preview and final output");
            Check(calls == 1 && !f.IsDisposed, "failed output keeps selection for retry");
            Key(Keys.Control | Keys.C);
            Check(calls == 2 && f.IsDisposed, "only successful copy closes capture");
        }
        using var form = new PreferencesForm(defaults);
        form.Show();
        void Preview(int tab, int page, string name)
        {
            form.SelectSubPage(tab, page);
            var until = Environment.TickCount64 + 320;
            do { Application.DoEvents(); Thread.Sleep(6); } while (Environment.TickCount64 < until);
            using var bmp = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            RenderDialog(form, bmp);
            bmp.Save(Path.Combine(AppContext.BaseDirectory, name + ".png"));
        }
        Preview(2, 1, "behavior");
        var field = Descendants(form).OfType<FluentButton>().Single(b => b.DropDown && b.AccessibleName == "截屏框选后");
        Check(field.Text == "复制并继续编辑", "default action shown");
        Preview(5, 0, "shortcuts");
        Check(Descendants(form).Any(c => c.Text == HotkeyDefinitions.QuickCopyLabel ||
            c.AccessibleName == HotkeyDefinitions.QuickCopyLabel), "quick capture hotkey shown");
    }
}
