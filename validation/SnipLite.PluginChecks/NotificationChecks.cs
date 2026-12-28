using SnipLite;
using SnipLite.Localization;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void NotificationChecks(bool render)
    {
        var original = Toast.Preferences;
        var previous = LanguageService.CurrentLanguage;
        try
        {
            var settings = new AppSettings { DisplayLanguage = "zh-CN", ShowShortcutHints = false };
            Toast.Configure(settings);
            var saves = 0;
            using var form = new PreferencesForm(settings, PreferencesForm.InterfaceTab, saveSettings: () => saves++)
            {
                StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000)
            };
            form.Applied += () => Toast.Configure(settings);
            form.SelectSubPage(1, 5);
            if (render) { form.Show(); Application.DoEvents(); }
            else LoadPreferences(form);
            FluentToggle Toggle(string name) => Descendants(form).OfType<FluentToggle>().Single(t => t.Text == name);
            var master = Toggle("显示操作通知");
            var kinds = Enum.GetValues<ToastKind>();
            var labels = new Dictionary<ToastKind, string>
            {
                [ToastKind.Copy] = "截屏与复制", [ToastKind.Color] = "复制颜色与坐标",
                [ToastKind.SaveAs] = "另存为成功", [ToastKind.QuickSave] = "快速保存成功",
                [ToastKind.Pin] = "贴图操作", [ToastKind.Recognition] = "文字与二维码识别",
                [ToastKind.Configuration] = "配置导入与导出", [ToastKind.Error] = "操作失败",
                [ToastKind.HotkeyConflict] = "快捷键冲突"
            };
            Check(master.Checked && kinds.All(Toast.Allows), "notifications default on independently of hints");
            foreach (var kind in kinds)
            {
                var item = Toggle(labels[kind]);
                item.Checked = false;
                Check(kinds.All(other => Toast.Allows(other) == (other != kind)), $"only {kind} disabled");
                item.Checked = true;
            }
            Toggle("快速保存成功").Checked = false;
            Toggle("贴图操作").Checked = false;
            master.Checked = false;
            Check(saves == kinds.Length * 2 + 3 && kinds.All(k => !Toast.Allows(k) && !Toggle(labels[k]).Enabled),
                "master disables children in place without saving them again");
            Toast.Error("suppressed");
            Toast.Show(ToastKind.Copy, "suppressed");
            Check(Toast.HotkeyWarning("suppressed", () => { }) == null && !Application.OpenForms.OfType<Toast>().Any(),
                "master blocks success, failure and conflict cards");
            master.Checked = true;
            Check(kinds.All(k => Toggle(labels[k]).Enabled && Toast.Allows(k) == (k is not (ToastKind.QuickSave or ToastKind.Pin))),
                "reenabling restores independent choices");
            if (render)
            {
                form.Height += 160 * form.DeviceDpi / 96;
                Application.DoEvents();
                using var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
                RenderDialog(form, image);
                image.Save(Path.Combine(AppContext.BaseDirectory, "notifications.png"));
            }
            typeof(PreferencesForm).GetMethod("ResetAll", CaptureMembers)!.Invoke(form, null);
            Check(kinds.All(Toast.Allows) && !settings.ShowShortcutHints, "reset only restores this page");
            form.SelectSubPage(1, 0);
            typeof(PreferencesForm).GetMethod("ResetAll", CaptureMembers)!.Invoke(form, null);
            Check(form.Font.Height > 0, "reset with unchanged appearance keeps the live font");
            form.SelectSubPage(1, 4);
            Toggle("显示快捷键提示").Checked = true;
            Check(settings.ShowShortcutHints && Toggle("放大镜").Enabled && kinds.All(Toast.Allows),
                "shortcut master has its own binding");
            form.SelectSubPage(1, 3);
            Check(Toggle("放大镜中显示遮罩").Checked && Toggle("放大镜中显示边框").Checked
                && !Toggle("放大镜中显示锚点").Checked, "magnifier appearance is grouped together");
            form.SelectSubPage(1, 2);
            Check(Descendants(form).Any(c => c.Text == "托盘图标") && Descendants(form).Any(c => c.Text == "托盘菜单"),
                "tray icon and menu share one page");
            form.SelectSubPage(0, 1);
            Check(Toggle("自动备份配置文件").Checked && Descendants(form).Any(c => c.Text == "导入配置")
                && Descendants(form).Any(c => c.Text == "日志级别"), "backup, transfer and logs share one page");
            form.Close();

            foreach (var language in LanguageService.Languages)
            {
                using var page = new PreferencesForm(new AppSettings { DisplayLanguage = language.Code, InterfaceFontSize = 13 }, 1);
                LoadPreferences(page);
                for (var index = 0; index < 6; index++)
                {
                    page.SelectSubPage(1, index);
                    var header = page.Controls.OfType<Panel>().Single(p => p.Controls.OfType<FluentButton>().Count() == 6);
                    var controls = header.Controls.Cast<Control>().ToArray();
                    foreach (var width in new[] { page.MinimumSize.Width, 1160 * page.DeviceDpi / 96 })
                    {
                        page.Width = width;
                        Check(header.Bottom == CurrentPage(page).Top && controls.All(c => c.Parent == header
                            && header.ClientRectangle.Contains(c.Bounds) && !controls.Any(other => other != c && c.Bounds.IntersectsWith(other.Bounds))),
                            $"header wraps without overlap {language.Code} page {index} at {width}");
                        Check(controls.OfType<FluentButton>().Single(b => b.Selected) == controls[index],
                            "resize keeps the current tab and controls");
                    }
                }
            }
        }
        finally
        {
            Toast.Configure(original);
            LanguageService.Configure(previous);
        }
    }
}
