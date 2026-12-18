using SnipLite;
using SnipLite.Localization;
using SnipLite.Plugins;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void RenderDialog(Form form, Bitmap target)
    {
        using var graphics = Graphics.FromImage(target);
        var dc = graphics.GetHdc();
        try { Check(PrintWindow(form.Handle, dc, 3), "render " + form.Name); }
        finally { graphics.ReleaseHdc(dc); }
    }

    private static void CheckIconMasks()
    {
        using var stream = typeof(FluentIcons).Assembly.GetManifestResourceStream("SnipLite.ControlIcons.png")!;
        using var atlas = new Bitmap(stream);
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var masks = ((Lazy<Bitmap[]>)typeof(FluentIcons).GetField("ControlIcons", flags)!.GetValue(null)!).Value;
        for (var i = 0; i < masks.Length; i++)
        {
            var mask = masks[i];
            var columns = atlas.Width / mask.Width;
            var left = i % columns * mask.Width;
            var top = i / columns * mask.Height;
            Check(mask.PixelFormat == System.Drawing.Imaging.PixelFormat.Format8bppIndexed, $"compact icon mask {i}");
            for (var y = 0; y < mask.Height; y++)
            for (var x = 0; x < mask.Width; x++)
                if (mask.GetPixel(x, y).A != atlas.GetPixel(left + x, top + y).A)
                    throw new InvalidDataException($"Icon mask {i} changed alpha at {x},{y}.");
        }
    }

    private static void SettingsIcons()
    {
        CheckIconMasks();
        var root = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        using var plugins = new PluginManager(new FakeHost(), () => false, Path.Combine(root, "plugins.json"), root);
        foreach (var (language, dark) in new[] { ("zh-CN", false), ("zh-CN", true), ("en-US", false), ("en-US", true) })
        {
            using var theme = AppTheme.Override(dark);
            var settings = new AppSettings { DisplayLanguage = language, AutoSave = true, SaveDirectory = root };
            using var form = new PreferencesForm(settings, plugins: plugins, history: new CaptureHistory(root))
            {
                HistoryStore = new AutoSavedCaptures(root)
            };
            // Exercise the catalog row without starting a network request.
            typeof(PreferencesForm).GetField("_catalog", CaptureMembers)!.SetValue(form, Array.Empty<CatalogPlugin>());
            LoadPreferences(form);
            int[] pages = [3, 2, 3, 3, 2, 2, 1, 1, 2, 2];
            for (var tab = 0; tab < pages.Length; tab++)
            for (var page = 0; page < pages[tab]; page++)
            {
                form.SelectSubPage(tab, page);
                CheckRows();
            }
            settings.AutoSave = false;
            form.SelectSubPage(PreferencesForm.HistoryTab, 1);
            CheckRows();

            void CheckRows()
            {
                foreach (var row in Descendants(form).OfType<FluentSettingRow>())
                {
                    // Unlabelled button strips and history filters have no icon column.
                    var title = row.Controls.Cast<Control>().FirstOrDefault(c => c is Label or FluentToggle);
                    if (title == null || title.Text.Length == 0) continue;
                    var icon = row.Controls[0];
                    Check(icon is Panel && icon.Right <= title.Left, "missing icon: " + title.Text);
                    Check(FluentIcons.HasIcon(icon.Name), "unknown icon: " + icon.Name);
                    using var image = new Bitmap(icon.Width, icon.Height);
                    icon.DrawToBitmap(image, icon.ClientRectangle);
                    var background = image.GetPixel(0, 0);
                    var ink = 0;
                    for (var y = 0; y < image.Height; y++)
                    for (var x = 0; x < image.Width; x++)
                        if (Math.Abs(image.GetPixel(x, y).R - background.R) > 50) ink++;
                    Check(ink > 10, "blank icon: " + title.Text);
                }
            }
        }
    }

    private static void SettingsUi()
    {
        static void WaitForPaint()
        {
            var end = Environment.TickCount64 + 340;
            do { Application.DoEvents(); Thread.Sleep(10); } while (Environment.TickCount64 < end);
        }
        static void SaveWindow(Form form, string name)
        {
            using var bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            RenderDialog(form, bitmap);
            bitmap.Save(Path.Combine(AppContext.BaseDirectory, $"settings-{name}.png"));
        }
        LanguageService.Configure("zh-CN");
        foreach (var dark in new[] { false, true })
        {
            using var theme = AppTheme.Override(dark);
            var mode = dark ? "dark" : "light";
            var settings = new AppSettings { DisplayLanguage = "zh-CN", TranslationProvider = TranslationProviderKind.Bing };
            using var form = new PreferencesForm(settings) { TopMost = true };
            form.Show();
            WaitForPaint();
            bool HasConfig() => Descendants(form).OfType<FluentButton>().Any(b => b.Text == "配置微软密钥");
            Check(!HasConfig(), "Bing has no unrelated configuration");
            SaveWindow(form, "bing-" + mode);
            if (Descendants(form).OfType<FluentButton>().SingleOrDefault(b => b.Text == "下载增强模型…") is { } getModel)
            {
                using var cancelTimer = new System.Windows.Forms.Timer { Interval = 180 };
                cancelTimer.Tick += (_, _) =>
                {
                    cancelTimer.Stop();
                    var dialog = Application.OpenForms.OfType<FluentDialog>().Single();
                    try
                    {
                        Check(dialog.AcceptButton is Button { Text: "下载安装", Enabled: true } &&
                            Descendants(dialog).OfType<FluentButton>().Any(b => b.Text == "导入离线包…"),
                            "Small requires an explicit choice of download or import");
                        SaveWindow(dialog, "ocr-install-" + mode);
                    }
                    finally { dialog.CancelButton!.PerformClick(); }
                };
                cancelTimer.Start();
                getModel.PerformClick();
                Check(!cancelTimer.Enabled && settings.OcrModel == OcrModelKind.Tiny &&
                    Descendants(form).Any(b => b.Name == nameof(settings.OcrModel) && b.Text.Contains("Tiny")),
                    "cancel keeps the original OCR selection");
            }
            var field = Descendants(form).OfType<FluentButton>().Single(b => b.DropDown && b.AccessibleName == "翻译服务");
            field.PerformClick();
            WaitForPaint();
            var choices = (ListBox)Control.FromHandle(GetFocus())!;
            var boundary = AiProviders.All.Length;
            Check(choices.Items.Count == TranslationProviders.Choices.Length && choices.SelectedIndex == boundary
                && choices.GetItemHeight(0) > choices.GetItemHeight(1)
                && choices.GetItemHeight(boundary) > choices.GetItemHeight(boundary + 1), "headers are not selectable options");
            using (var snapshot = new Bitmap(choices.Width, choices.Height))
            {
                choices.DrawToBitmap(snapshot, choices.ClientRectangle);
                snapshot.Save(Path.Combine(AppContext.BaseDirectory, "translation-groups-" + mode + ".png"));
            }
            var captionPoint = (IntPtr)((choices.GetItemRectangle(0).Top + 3) << 16 | 12);
            SendLanguageListMessage(choices.Handle, 0x0201, 1, captionPoint);
            SendLanguageListMessage(choices.Handle, 0x0202, 0, captionPoint);
            Check(choices.SelectedIndex == boundary && choices.Visible, "clicking a header does not switch service");
            SendLanguageListMessage(choices.Handle, 0x0100, (IntPtr)Keys.Up, IntPtr.Zero);
            Check(choices.SelectedIndex == boundary - 1, "navigate directly between groups");
            CloseChooser(choices, Keys.Escape);
            Check(settings.TranslationProvider == TranslationProviderKind.Bing, "escape preserves current provider");
            foreach (var provider in TranslationProviders.Choices)
            {
                settings.TranslationProvider = provider.Kind;
                form.SelectTab(1);
                form.SelectTab(0);
                Application.DoEvents();
                Check(HasConfig() == (provider.Kind == TranslationProviderKind.Microsoft), "configuration follows " + provider.Label);
                Check(Descendants(form).OfType<FluentButton>().Any(b => b.Text == "配置 AI") == (AiProviders.Find(provider.Kind) != null),
                    "AI settings follow the provider preset");
                if (provider.Kind == TranslationProviderKind.DeepSeek) SaveWindow(form, "deepseek-" + mode);
            }
            SaveWindow(form, "azure-" + mode);
            using var timer = new System.Windows.Forms.Timer { Interval = 250 };
            timer.Tick += (_, _) =>
            {
                var dialog = Application.OpenForms.OfType<FluentDialog>().Single();
                timer.Stop();
                try
                {
                    var fields = Descendants(dialog).OfType<TextBox>().ToArray();
                    Check(fields.Length == 2 && fields[0].UseSystemPasswordChar && fields.All(t => t.Text.Length == 0), "empty mock form");
                    Check(Descendants(dialog).OfType<Label>().All(label =>
                        dialog.ClientRectangle.Contains(dialog.RectangleToClient(label.RectangleToScreen(label.ClientRectangle)))),
                        "labels within dialog");
                    SaveWindow(dialog, "dialog-" + mode);
                }
                finally { dialog.DialogResult = DialogResult.Cancel; }
            };
            timer.Start();
            var result = typeof(PreferencesForm).GetMethod("ShowMicrosoftTranslatorDialog", CaptureMembers)!.Invoke(form, [null, true]);
            Check(result == null && !timer.Enabled, "cancel does not change credentials");
            form.SelectTab(3);
            Descendants(form).OfType<FluentButton>().Single(b => b.Text == "行为").PerformClick();
            Application.DoEvents();
            var gesture = Descendants(form).OfType<FluentButton>().Single(b => b.AccessibleName == "贴图选字方式");
            Check(gesture.Text == "直接拖动", "default gesture");
            SaveWindow(form, "pin-" + mode);
            settings.PinDirectTextSelection = false;
            settings.PinTextModifier = Keys.Shift;
            form.SelectTab(0);
            form.SelectTab(3);
            Check(Descendants(form).OfType<FluentButton>().Any(b => b.Text == "Shift + 拖动"), "preserve existing modifier");
            using var menu = SnipMenu.Create(settings.CreateInterfaceFont());
            menu.Items.Add(SnipMenu.Item("截屏", shortcut: "F1"));
            menu.Items.Add(SnipMenu.Item("长截图…", shortcut: "F4"));
            menu.Items.Add(SnipMenu.Item("贴图 / 恢复贴图", shortcut: "F3"));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(SnipMenu.Item("首选项…"));
            menu.Items.Add(SnipMenu.Item("退出"));
            using var backdrop = new Form { BackColor = Color.SteelBlue, StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.None, TopMost = true, Size = new Size(850, 670) };
            backdrop.Show();
            backdrop.BringToFront();
            // This pixel test needs a stable surface even if another window takes focus.
            menu.AutoClose = false;
            menu.Show(backdrop, new Point(70, 70));
            WaitForPaint();
            var bounds = Rectangle.Inflate(menu.Bounds, 12, 12);
            Check(menu.Visible && backdrop.Bounds.Contains(bounds), $"menu above solid surface {menu.Visible} {bounds} {backdrop.Bounds}");
            using var shot = new Bitmap(bounds.Width, bounds.Height);
            using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            shot.Save(Path.Combine(AppContext.BaseDirectory, $"settings-menu-{mode}.png"));
            foreach (var x in new[] { 12, shot.Width - 13 })
            foreach (var y in new[] { 12, shot.Height - 13 })
            {
                var c = shot.GetPixel(x, y);
                Check(c.B > c.R + 20, $"menu exterior clipped at {x},{y} {c}");
            }
            menu.Close();
        }
    }
}
