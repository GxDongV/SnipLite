using SnipLite;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void HotkeyDialog()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "hotkey-ui");
        Directory.CreateDirectory(folder);
        var original = LanguageService.CurrentLanguage;
        try
        {
            LanguageService.Configure("zh-CN");
            foreach (var mode in new[] { "light", "dark", "contrast" })
            {
                using var theme = AppTheme.Override(mode == "dark", highContrast: mode == "contrast");
                var settings = new AppSettings { DisplayLanguage = "zh-CN", PinHotkey = Keys.F3 };
                using var owner = new PreferencesForm(settings, PreferencesForm.ControlTab)
                    { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
                owner.HotkeyAvailable = key => key != Keys.F22;
                owner.Show();
                Application.DoEvents();
                Exception? error = null;
                owner.BeginInvoke(() =>
                {
                    var dialog = Application.OpenForms.OfType<FluentDialog>().Single();
                    try
                    {
                        var box = Descendants(dialog).OfType<HotkeyBox>().Single();
                        var confirm = (FluentButton)dialog.AcceptButton!;
                        var panel = dialog.Controls.OfType<FlowLayoutPanel>().Single();
                        var input = typeof(HotkeyBox).GetMethod("ProcessCmdKey", CaptureMembers)!;
                        void Key(Keys key) => input.Invoke(box, [new Message(), key]);
                        void Snapshot(string name)
                        {
                            dialog.PerformLayout();
                            dialog.Refresh();
                            using var image = new Bitmap(dialog.Width, dialog.Height);
                            dialog.DrawToBitmap(image, dialog.ClientRectangle);
                            image.Save(Path.Combine(folder, $"{mode}-{name}.png"));
                            Check(panel.Left > 0 && panel.Top > 0 && panel.Right < dialog.Width && panel.Bottom < dialog.Height,
                                $"content leaves the rounded outline visible: {panel.Bounds} / {dialog.ClientRectangle}");
                            var background = AppTheme.Current.Window.ToArgb();
                            Check(new[] { image.GetPixel(0, image.Height / 2), image.GetPixel(image.Width - 1, image.Height / 2),
                                image.GetPixel(image.Width / 2, 0), image.GetPixel(image.Width / 2, image.Height - 1) }
                                .All(color => color.ToArgb() != background), "all four edges are visible");
                            Check(Descendants(dialog).OfType<FluentButton>().All(b => b.Parent!.ClientRectangle.Contains(b.Bounds)),
                                "buttons fit inside the dialog");
                        }
                        Check(box.Focused && !confirm.Enabled, "input initially focused, unchanged binding cannot be saved");
                        Snapshot("initial");
                        owner.RecordHotkey(Keys.F3);
                        Check(!confirm.Enabled && Descendants(dialog).OfType<Label>().Any(l =>
                            l.AccessibleRole == AccessibleRole.Alert && l.ForeColor == AppTheme.Current.ErrorText),
                            "conflict is an alert and blocks saving");
                        Snapshot("conflict");
                        Key(Keys.F22);
                        confirm.PerformClick();
                        Check(!confirm.Enabled && box.Focused && box.AccessibleDescription == UiText.T("组合键被占用或由系统保留，请重新输入。"),
                            "reserved keys block confirmation and return focus to the input");
                        Snapshot("reserved");
                        Key(Keys.Control | Keys.Shift | Keys.F12);
                        Check(confirm.Enabled && confirm.BackColor == AppTheme.Current.Accent, "valid edit enables the primary button");
                        Snapshot("ready");
                        using (AppTheme.Override(mode != "dark"))
                            Check(Descendants(dialog).OfType<Label>().Any(l => l.Text == box.AccessibleDescription &&
                                l.ForeColor == AppTheme.Current.Muted) && confirm.BackColor == AppTheme.Current.Accent,
                                "prompt and action follow live theme changes");
                        Key(Keys.F1);
                        Check(!confirm.Enabled, "restoring the initial shortcut disables saving");
                        Snapshot("unchanged");
                    }
                    catch (Exception ex) { error = ex; }
                    finally { dialog.CancelButton!.PerformClick(); }
                });
                Action<Keys> save = _ => throw new InvalidOperationException("unexpected save");
                typeof(PreferencesForm).GetMethod("EditHotkey", CaptureMembers)!.Invoke(owner,
                    [nameof(AppSettings.CaptureHotkey), "截屏", Keys.F1, save]);
                if (error is not null) throw new InvalidOperationException(mode, error);
            }
        }
        finally { LanguageService.Configure(original); }
    }
}
