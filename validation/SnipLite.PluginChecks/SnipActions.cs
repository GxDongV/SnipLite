using SnipLite;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void SnipActions()
    {
        LanguageService.Configure("zh-CN");
        var defaults = new AppSettings();
        Check(defaults.CloseCaptureAfterSave && AppSettings.Reset().CloseCaptureAfterSave, "close on save defaults to on");
        Check(defaults.AfterSelection == SnipCompletion.CopyAndEdit && defaults.CopyCaptureHotkey == Keys.None,
            "preserve normal default and avoid registering a new shortcut");
        var file = Path.Combine(Path.GetTempPath(), $"snip-settings-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(file, "{}");
            Check(AppSettings.LoadFrom(file).CloseCaptureAfterSave, "older profiles default to closing after save");
            new AppSettings { CloseCaptureAfterSave = false, AutoBackup = false }.SaveTo(file);
            Check(!AppSettings.LoadFrom(file).CloseCaptureAfterSave, "explicit keep-open choice survives reload");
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
        CheckCaptureExit(screen);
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
        Check(Descendants(form).OfType<FluentToggle>().Single(t => t.Text == "保存后自动关闭截图窗口").Checked,
            "capture behavior shows close after save enabled");
        var field = Descendants(form).OfType<FluentButton>().Single(b => b.DropDown && b.AccessibleName == "截屏框选后");
        Check(field.Text == "复制并继续编辑", "default action shown");
        Preview(5, 0, "shortcuts");
        Check(Descendants(form).Any(c => c.Text == HotkeyDefinitions.QuickCopyLabel ||
            c.AccessibleName == HotkeyDefinitions.QuickCopyLabel), "quick capture hotkey shown");
    }

    private static void CheckCaptureExit(Rectangle screen)
    {
        var region = new Rectangle(screen.Left + 80, screen.Top + 80, 280, 160);
        var settings = new AppSettings { DetectWindows = false, DetectElements = false, IgnoreInjectedCopy = false,
            ShowCrosshair = false, AutoMagnifier = false, AfterSelection = SnipCompletion.Edit, DisplayLanguage = "zh-CN" };
        static void Key(CaptureForm form, Keys key) => typeof(CaptureForm).GetMethod("ProcessCmdKey", CaptureMembers)!
            .Invoke(form, [Message.Create(form.Handle, 0, 0, 0), key]);

        const uint rightDown = 0x204, rightUp = 0x205;
        foreach (var point in new[] { 140 | (120 << 16), 20 | (20 << 16) })
        {
            using var form = new CaptureForm(screen, CaptureMode.Snip, settings, region);
            form.Show();
            Application.DoEvents();
            var handle = form.Handle;
            SendLanguageListMessage(handle, rightDown, 2, point);
            Application.DoEvents();
            Check(!form.IsDisposed && form.Visible && form.Capture, "overlay owns the pointer until right button up");
            SendLanguageListMessage(handle, rightUp, 0, point + 5);
            Application.DoEvents();
            Check(form.IsDisposed, "right release cancels inside and outside the selection");
        }

        settings.ExitCaptureOnDeactivate = true;
        foreach (var close in new[] { true, false })
        {
            settings.CloseCaptureAfterSave = close;
            using var form = new CaptureForm(screen, CaptureMode.Snip, settings, region);
            form.Show();
            Application.DoEvents();
            var saved = 0;
            form.SavedAs += (image, bounds) =>
            {
                Check(!form.IsDisposed && image.Size == region.Size && bounds == region, "save records history before close");
                saved++;
            };
            form.SaveImageAs = (_, _, _, _) =>
            {
                typeof(CaptureForm).GetMethod("OnDeactivate", CaptureMembers)!.Invoke(form, [EventArgs.Empty]);
                Application.DoEvents();
                return false;
            };
            Key(form, Keys.Control | Keys.S);
            Check(form.Visible && saved == 0, "cancelled dialog preserves editor");
            form.SaveImageAs = (_, _, _, _) => true;
            typeof(CaptureForm).GetMethod("InvokeToolbarItem", CaptureMembers)!.Invoke(form, ["save"]);
            Check(form.IsDisposed == close && saved == 1, "toolbar save honors the close preference");

            using var quick = new CaptureForm(screen, CaptureMode.Snip, settings, region);
            quick.Show();
            Application.DoEvents();
            var attempts = 0;
            quick.OutputRequested += result =>
            {
                result.Image.Dispose();
                return ++attempts == 2;
            };
            Key(quick, Keys.Control | Keys.Shift | Keys.S);
            Check(quick.Visible && attempts == 1, "failed quick save keeps selection");
            Key(quick, Keys.Control | Keys.Shift | Keys.S);
            Check(quick.IsDisposed == close && attempts == 2, "quick save honors the close preference");
        }
    }
}
