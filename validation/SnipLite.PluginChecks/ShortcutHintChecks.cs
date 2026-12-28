using SnipLite;
using SnipLite.Localization;
using SnipLite.Plugin.Abstractions;
using SnipLite.Plugins;
using SnipLite.ScrollCapture;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void CheckShortcutHints(bool render)
    {
        LanguageService.Configure("zh-CN");
        var settings = new AppSettings { DisplayLanguage = "zh-CN", MagnifierHints = false };
        var hints = settings.Hints;
        var host = new PluginHostServices(settings, (_, _) => { });
        using var image = new PluginImage(new Bitmap(180, 100));
        using var preview = host.CreatePreview(image);
        var tools = preview.Controls.OfType<ToolStrip>().Single();
        string Tip(string id) => tools.Items[id]!.ToolTipText ?? "";
        Check(Tip("copy").Contains("Ctrl+C") && Tip("rect").Contains("R") && hints.Recognizing(true).Contains("Esc"),
            "viewer starts with edit and recognition hints");
        settings.ShowShortcutHints = false;
        host.RefreshShortcutHints();
        Check(!hints.Capture && !hints.Magnifier && !hints.Toolbar && !hints.Pin && !hints.Tray
            && !hints.Recognition && !host.ShowShortcutHints, "master covers every presentation surface");
        Check(settings.ShowToast && settings.HotkeysEnabled && settings.CaptureHotkey == Keys.F1,
            "notifications and shortcuts are independent");
        Check(Tip("copy") == "复制" && Tip("rect") == "矩形" && Tip("actual") == "原始大小"
            && tools.Items["copy"]!.AccessibleName!.Contains("Ctrl+C"), "open viewer updates without losing accessibility");
        Check(hints.Recognizing(true) == "正在识别文字…" && hints.Recognizing(false) == "正在识别二维码 / 条码…"
            && hints.TextSelection(true) == "拖动选字" && hints.TextSelection(false).Contains("未识别到文字")
            && hints.TextCopied(true) == "已复制全部文字" && hints.TextCopied(false).Contains("已复制选中文字"),
            "key-free OCR messages remain actionable and nonempty");
        using (var result = new RecognitionResultForm("Esc Ctrl+C", settings))
            Check(Descendants(result).OfType<Label>().All(label => !label.Text.Contains("Esc"))
                && Descendants(result).OfType<TextBox>().Single().Text == "Esc Ctrl+C", "QR text is never filtered");
        using (var session = new ScrollCaptureForm(host, new Rectangle(100, 100, 180, 100), CancellationToken.None))
        {
            var tips = (ToolTip)typeof(ScrollCaptureForm).GetField("_tips", CaptureMembers)!.GetValue(session)!;
            var cancel = (Control)typeof(ScrollCaptureForm).GetField("_cancel", CaptureMembers)!.GetValue(session)!;
            Check(tips.GetToolTip(cancel) == "取消截图", "bundled plugin honors the host hint preference");
        }
        foreach (var enabled in new[] { false, true })
        {
            settings.ShowShortcutHints = enabled;
            host.RefreshShortcutHints();
            using var form = new PreferencesForm(settings, 1);
            form.SelectSubPage(1, 4);
            if (render) { form.Show(); Application.DoEvents(); }
            else LoadPreferences(form);
            var toggles = Descendants(form).OfType<FluentToggle>().ToArray();
            var master = toggles.Single(t => t.Text == "显示快捷键提示");
            Check(toggles.Length == 8 && master.Enabled && master.Checked == enabled
                && toggles.Where(t => t != master).All(t => t.Enabled == enabled && t.Checked == (t.Text != "放大镜")),
                "master disables the seven switches without replacing choices");
            if (!render) continue;
            using var shot = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            RenderDialog(form, shot);
            shot.Save(Path.Combine(AppContext.BaseDirectory, $"shortcut-hints-{enabled}.png"));
        }
        Check(!hints.Magnifier && hints.Capture && Tip("copy").Contains("Ctrl+C") && hints.Plugin,
            "re-enabling respects saved choices");
        settings.RecognitionShortcutHints = false;
        settings.PluginShortcutHints = false;
        host.RefreshShortcutHints();
        Check(!host.ShowShortcutHints && hints.TextSelection(true) == "拖动选字" && Tip("copy").Contains("Ctrl+C"),
            "plugin and recognition switches leave the toolbar independent");
        foreach (var language in LanguageService.Languages)
        {
            LanguageService.Configure(language.Code);
            using var page = new PreferencesForm(new AppSettings { DisplayLanguage = language.Code }, 1);
            page.SelectSubPage(1, 4);
            LoadPreferences(page);
            page.Size = page.MinimumSize;
            var tab = Descendants(page).OfType<FluentButton>().Single(t => t.Text == UiText.T("快捷键提示"));
            Check(tab.Right <= tab.Parent!.ClientSize.Width, language.Code + " shortcut tab fits at minimum width");
            foreach (var option in Descendants(page).OfType<FluentToggle>())
                Check(TextRenderer.MeasureText(option.Text, option.Font).Width <= option.Width - 51 * page.DeviceDpi / 96,
                    language.Code + " switch fits: " + option.Text);
            foreach (var id in new[] { "rect", "arrow", "marker", "pen", "ellipse", "mosaic", "text", "step",
                "eraser", "undo", "redo", "pin", "copy", "close", "save", "ocr" })
            {
                var tip = AnnotationBar.Hint(id, id == "ocr", false);
                Check(tip.Length > 0 && !tip.Contains("Ctrl+") && !tip.Contains("Esc")
                    && tip != AnnotationBar.Hint(id, id == "ocr"), language.Code + " short label: " + id);
            }
            Check(AnnotationBar.Hint("ocr", false, false) == AnnotationBar.Hint("ocr", false),
                "OCR acronym is not a shortcut");
        }
    }
}
