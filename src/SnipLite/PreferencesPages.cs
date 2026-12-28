namespace SnipLite;

internal sealed partial class PreferencesForm
{
    private readonly int[] _subPages = new int[TabIcons.Length];
    private const int SubPageTabsH = 44;
    private readonly HashSet<string> _sectionProperties = new();
    private readonly List<Action> _hotkeyRowUpdates = new();
    private string[] _pluginHotkeyIds = [];
    private bool IsHotkeysPage => _selected == ControlTab && _subPages[ControlTab] == 0;
    public event Action<bool>? HotkeyEditing;
    internal event Action? RecheckHotkeys;
    private HotkeyBox? _recordingBox;
    private bool _focusConflict;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<Keys, bool>? HotkeyAvailable { get; set; }

    private void SubPages(string[] names, params Action[] pages)
    {
        var selected = Math.Clamp(_subPages[_selected], 0, pages.Length - 1);
        var tabs = _selected == InterfaceTab ? _layoutHeader : _page;
        var x = _labelX;
        for (var i = 0; i < names.Length; i++)
        {
            var index = i;
            var button = new FluentButton { Selected = i == selected }; StyleButton(button, names[i]);
            button.Location = new Point(x, _y);
            button.BackColor = i == selected ? Page : Field;
            button.FlatAppearance.BorderColor = i == selected ? _s.Accent : FieldEdge;
            button.Click += (_, _) => { _subPages[_selected] = index; ShowTab(_selected); };
            tabs.Controls.Add(button); x += button.Width + Px(4);
        }
        if (tabs == _page) _y += Px(SubPageTabsH);
        _captions = false;
        pages[selected]();
    }

    // Keep tabs above long settings lists. Reuse measured widths when wrapping.
    private int LayoutInterfaceHeader()
    {
        var pad = Px(PagePad);
        var right = pad + ContentWidth();
        var x = pad;
        var y = pad;
        var bottom = y;
        foreach (Control child in _layoutHeader.Controls)
        {
            if (child is FluentButton)
            {
                if (x > pad && x + child.Width > right)
                {
                    x = pad;
                    y = bottom + Px(4);
                }
                child.Location = new Point(x, y);
                x = child.Right + Px(4);
            }
            else
            {
                // The toolbar title and preview follow the last row of tabs.
                child.Top = bottom + (child is Label ? pad : 0);
            }
            bottom = child.Bottom;
        }
        return bottom + pad;
    }
    private object Value(string name) { _sectionProperties.Add(name); return typeof(AppSettings).GetProperty(name)!.GetValue(_s)!; }
    private void Set(string name, object value)
    {
        Change(() => typeof(AppSettings).GetProperty(name)!.SetValue(_s, value));
        if (name == nameof(_s.DisplayLanguage)) RefreshLanguage();
    }
    private FluentToggle Flag(string label, string name, string? icon = null) =>
        Check(label, (bool)Value(name), value => Set(name, value), icon);
    private void Number(string label, string name, int min, int max, string suffix = "")
        => Row(label, MakeNumber(min, max, Convert.ToInt32(Value(name)), 140, value => Set(name, value)), MakeStatic(suffix));
    private void Choice(string label, string name, string[] labels, object[] values)
    {
        var value = Value(name);
        Row(label, MakeChooser(labels, Math.Max(0, Array.IndexOf(values, value)), index => Set(name, values[index])));
    }
    private void ColorRow(string label, string name)
    {
        var button = new FluentButton { Tag = "color-swatch" }; StyleButton(button, "选择颜色");
        void SetSwatch(Color color)
        {
            button.BackColor = color;
            button.ForeColor = AppTheme.ContrastingTone(color);
        }
        SetSwatch(Color.FromArgb((int)Value(name)));
        button.Click += (_, _) =>
        {
            using var dialog = new ColorDialog { Color = button.BackColor, FullOpen = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            SetSwatch(dialog.Color);
            Set(name, dialog.Color.ToArgb());
        };
        Row(label, button);
    }
    private void FontRow(string label, string family, string size)
    {
        Value(family); Value(size);
        var button = new FluentButton(); StyleButton(button, $"{Value(family)}, {Value(size)}");
        button.Width = Math.Min(Px(320), FillWidth());
        button.Click += (_, _) =>
        {
            using var initial = new Font((string)Value(family), Convert.ToSingle(Value(size)));
            using var dialog = new FontDialog { Font = initial, MinSize = family == nameof(_s.InterfaceFont) ? 7 : 6, MaxSize = family == nameof(_s.InterfaceFont) ? 14 : 100, ShowEffects = false, FontMustExist = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            typeof(AppSettings).GetProperty(family)!.SetValue(_s, dialog.Font.Name);
            typeof(AppSettings).GetProperty(size)!.SetValue(_s, dialog.Font.SizeInPoints);
            if (family == nameof(_s.InterfaceFont))
            {
                ApplyInterfaceFont();
                Persist();
                ShowTab(_selected);
                return;
            }
            button.Text = $"{dialog.Font.Name}, {dialog.Font.SizeInPoints:0.#}";
            Persist();
            if (family == nameof(_s.InterfaceFont))
            {
                ApplyInterfaceFont();
                ShowTab(_selected);
            }
        };
        Row(label, button);
    }
    private void FolderRow(string label, string name)
    {
        var text = MakeText((string)Value(name), 0); text.ReadOnly = true;
        var change = new FluentButton(); StyleButton(change, "更改");
        change.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog { SelectedPath = text.Text };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            text.Text = dialog.SelectedPath; Set(name, dialog.SelectedPath);
        };
        var open = new FluentButton(); StyleButton(open, "打开"); open.Click += (_, _) => Open(text.Text, false);
        RowFill(label, text, open, change);
    }
    private void GeneralPage()
    {
        Section("语言与识别", () => { });
        Choice("显示语言", nameof(_s.DisplayLanguage),
            new[] { UiText.T("跟随系统") }.Concat(Localization.LanguageService.Languages.Select(l => l.NativeName)).ToArray(),
            new object[] { Localization.LanguageService.SystemDefault }.Concat(Localization.LanguageService.Languages.Select(l => (object)l.Code)).ToArray());
        OcrModelRow();
        Value(nameof(_s.TranslationProvider));
        void SelectProvider(TranslationProviderKind requested)
        {
            if (_s.TranslationProvider == requested) return;
            if (requested == TranslationProviderKind.Microsoft && !MicrosoftTranslatorCredentials.HasKey()
                && ConfigureMicrosoftTranslator(requireKey: true) != true) return;
            if (AiProviders.Find(requested) is { } ai && !ai.Store.HasKey()
                && ConfigureAi(ai) != true) return;
            Set(nameof(_s.TranslationProvider), requested);
            ShowTab(_selected);
        }
        var translationService = StyleChooser(FluentChooser.CreateButton(owner =>
            TranslationProviders.ShowChoices(owner, _s.TranslationProvider, SelectProvider)));
        translationService.Text = TranslationProviders.Label(_s.TranslationProvider);
        var aiProvider = AiProviders.Find(_s.TranslationProvider);
        if (_s.TranslationProvider == TranslationProviderKind.Microsoft || aiProvider != null)
        {
            var configure = new FluentButton();
            StyleButton(configure, aiProvider != null ? "配置 AI" : "配置微软密钥");
            configure.Click += (_, _) =>
            {
                if (aiProvider != null)
                {
                    if (ConfigureAi(aiProvider) == false) SelectProvider(TranslationProviderKind.Bing);
                }
                else if (ConfigureMicrosoftTranslator() == false) SelectProvider(TranslationProviderKind.Bing);
            };
            Row("翻译服务", translationService, configure);
        }
        else Row("翻译服务", translationService);
        Choice("翻译显示方式", nameof(_s.PreferTranslationComparison),
            ["原位翻译", "对照翻译"], [false, true]);
        Section("启动与运行", () => { });
        Value(nameof(_s.StartWithWindows)); Value(nameof(_s.StartAsAdministrator));
        Check("开机启动", _s.StartWithWindows, async value =>
        {
            if (await ApplyStartupAsync(value, _s.StartAsAdministrator)) Set(nameof(_s.StartWithWindows), value);
            else if (!IsDisposed) ShowTab(_selected);
        });
        Check("以管理员身份开机启动", _s.StartAsAdministrator, async value =>
        {
            if (value) await EnableAdministratorStartupAsync();
            else if (!_s.StartWithWindows || await ApplyStartupAsync(true, false)) Set(nameof(_s.StartAsAdministrator), false);
            else if (!IsDisposed) ShowTab(_selected);
        });
        HintText("开启后，确认 Windows 授权即可立即重启 SnipLite。");
        Flag("保持快速响应", nameof(_s.KeepResponsive));
        Check("在图片的「打开方式」中显示 SnipLite", _openWith.Enabled, enabled =>
        {
            if (_openWith.TrySet(enabled)) return;
            Toast.Error(UiText.T("无法更新图片的打开方式。"));
            ShowTab(_selected);
        }, iconId: "image");
        HintText("仅为当前用户添加 PNG 和 JPEG 图片入口，保留默认看图程序。移动便携版后请重新开启。");
    }

    private void ConfigurationPage()
    {
        Flag("自动备份配置文件", nameof(_s.AutoBackup));
        var path = MakeText(AppSettings.FilePath, FillWidth()); path.ReadOnly = true;
        Row("配置文件", path);
        var import = new FluentButton(); StyleButton(import, "导入配置");
        var export = new FluentButton(); StyleButton(export, "导出配置");
        import.AccessibleName = import.Text;
        export.AccessibleName = export.Text;
        import.Click += async (_, _) => await TransferConfigurationAsync(import, importing: true);
        export.Click += async (_, _) => await TransferConfigurationAsync(export, importing: false);
        Row("", import, export);
        var openFolder = new FluentButton(); StyleButton(openFolder, "打开所在文件夹"); openFolder.Click += (_, _) => Open(AppSettings.FilePath, true);
        var open = new FluentButton(); StyleButton(open, "打开"); open.Click += (_, _) => OpenFile(AppSettings.FilePath);
        var change = new FluentButton(); StyleButton(change, "更改位置"); change.Click += (_, _) =>
        {
            using var dialog = new SaveFileDialog { Filter = UiText.T("JSON 配置|*.json"), FileName = Path.GetFileName(AppSettings.FilePath), InitialDirectory = Path.GetDirectoryName(AppSettings.FilePath) };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try { _s.MoveConfiguration(dialog.FileName); path.Text = AppSettings.FilePath; }
            catch (Exception ex) { Toast.Error(UiText.T("配置位置修改失败：") + ex.Message); }
        };
        Row("", openFolder, open, change);
        Choice("日志级别", nameof(_s.LogLevel), new[] { "关闭", "仅错误", "普通", "调试" }, new object[] { "Off", "Error", "Normal", "Debug" });
        AddButton(_controlX, "打开日志文件", () => OpenFile(AppLog.FilePath));
    }

    private bool? ConfigureMicrosoftTranslator(bool requireKey = false)
    {
        MicrosoftTranslatorCredentials? current = null;
        try { current = MicrosoftTranslatorCredentials.Load(); }
        catch (InvalidOperationException ex) { Toast.Error(ex.Message); }
        return ShowMicrosoftTranslatorDialog(current, requireKey);
    }

    private void AddTranslatorTitle(FluentDialog dialog, FlowLayoutPanel panel, int width)
    {
        var title = new Label
        {
            Text = dialog.Text, Font = _sectionFont, AutoSize = true, MaximumSize = new Size(width, 0),
            Margin = new Padding(0, 0, 0, Px(14))
        };
        dialog.EnableTitleDrag(title);
        panel.Controls.Add(title);
    }

    private TextBox AddTranslatorField(FlowLayoutPanel panel, int width, string label, string value, bool secret, Label? caption = null, Control? action = null)
    {
        var name = UiText.T(label, _s.DisplayLanguage);
        var editor = new TextBox { Width = width, UseSystemPasswordChar = secret, Text = value, AccessibleName = name };
        caption ??= new Label();
        caption.Text = name;
        caption.AutoSize = true;
        caption.MaximumSize = new Size(width, 0);
        caption.Margin = new Padding(0, 0, 0, Px(4));
        panel.Controls.Add(caption);
        var frame = new FluentInputFrame(editor) { Width = width, Height = Math.Max(Px(ControlH), Font.Height + Px(10)),
            Margin = new Padding(0, 0, 0, Px(12)) };
        if (action == null) panel.Controls.Add(frame);
        else
        {
            var row = new Panel { Width = width, Height = frame.Height, Margin = frame.Margin };
            action.Left = width - action.Width;
            action.Height = frame.Height;
            frame.Width = action.Left - Px(8);
            row.Controls.AddRange([frame, action]);
            panel.Controls.Add(row);
        }
        return editor;
    }

    private bool? ShowMicrosoftTranslatorDialog(MicrosoftTranslatorCredentials? current, bool requireKey)
    {
        using var dialog = new FluentDialog { Text = "Microsoft Translator", Font = Font };
        var panel = dialog.CreateContent(Px(20));
        var width = Math.Min(Px(420), Screen.FromControl(this).WorkingArea.Width - Px(64));
        AddTranslatorTitle(dialog, panel, width);
        var key = AddTranslatorField(panel, width, "Translator 密钥", current?.Key ?? "", true);
        var region = AddTranslatorField(panel, width, "资源区域", current?.Region ?? "", false);
        var hint = new Label
        {
            Text = UiText.T(requireKey ? "请输入 Azure Translator 密钥。全局资源可留空区域。" :
                "全局资源可留空区域。留空密钥并保存可清除配置。", _s.DisplayLanguage),
            Font = _hintFont, AccessibleRole = AccessibleRole.StaticText, AutoSize = true,
            MaximumSize = new Size(width, 0), Margin = new Padding(0, 0, 0, Px(18))
        };
        var save = new FluentButton { Enabled = !requireKey || !string.IsNullOrWhiteSpace(key.Text) };
        if (requireKey) key.TextChanged += (_, _) => save.Enabled = !string.IsNullOrWhiteSpace(key.Text);
        var cancel = new FluentButton { DialogResult = DialogResult.Cancel };
        StyleButton(save, "保存");
        StyleButton(cancel, "取消");
        save.Width = Math.Max(save.Width, Px(88));
        cancel.Width = Math.Max(cancel.Width, Px(88));
        save.Margin = Padding.Empty;
        cancel.Margin = new Padding(0, 0, Px(8), 0);
        var actions = new FlowLayoutPanel { Width = width, Height = save.Height, FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false, Margin = Padding.Empty };
        actions.Controls.AddRange([save, cancel]);
        panel.Controls.AddRange([hint, actions]);
        save.Click += (_, _) =>
        {
            try
            {
                MicrosoftTranslatorCredentials.Save(key.Text.Trim(), region.Text.Trim().ToLowerInvariant());
                dialog.DialogResult = DialogResult.OK;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
            {
                MessageBox.Show(dialog, UiText.T("无法保存微软翻译密钥，请检查本地目录权限后重试。"), dialog.Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        dialog.ConfigureActions(save, cancel, hint);
        dialog.ActiveControl = key;
        return dialog.ShowDialog(this) == DialogResult.OK ? !string.IsNullOrWhiteSpace(key.Text) : null;
    }

    private void InterfacePage()
    {
        HintText("界面与图标跟随 Windows 浅色 / 深色模式，切换后即时生效。");
        FontRow("界面字体", nameof(_s.InterfaceFont), nameof(_s.InterfaceFontSize));
        ColorRow("主题颜色", nameof(_s.AccentArgb));
    }
    private void TrayPage()
    {
        _captions = true;
        Choice("托盘图标", nameof(_s.TrayIconStyle), new[] { "自动", "彩色", "自定义" }, new object[] { "Auto", "Color", "Custom" });
        Value(nameof(_s.CustomTrayIcon));
        AddButton(_controlX, "选择图标文件…", () =>
        {
            using var dialog = new OpenFileDialog { Filter = UiText.T("图标与图片|*.ico;*.png;*.bmp"), CheckFileExists = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                using var preview = TrayIcons.LoadCustom(dialog.FileName);
                _s.CustomTrayIcon = dialog.FileName; Set(nameof(_s.TrayIconStyle), "Custom"); ShowTab(_selected);
            }
            catch (Exception ex) { Toast.Error("图标无法读取：" + ex.Message); }
        });
        HintText("自定义图标仅在本机读取，不会复制或上传。");
        TrayMenuPage();
    }
    private void MagnifierPage()
    {
        Choice("颜色值", nameof(_s.ColorHex), new[] { "RGB", "HEX" }, new object[] { false, true });
        Flag("隐藏 HEX 颜色值开头的 #", nameof(_s.ColorHideHash)); Flag("Hex 颜色值大写", nameof(_s.ColorUppercase));
        Flag("选区前自动显示放大镜", nameof(_s.AutoMagnifier));
        Flag("显示单像素准心", nameof(_s.ShowMagnifierReticle));
        Number("放大镜倍数", nameof(_s.MagnifierZoom), 2, 16, "倍");
        HintText("截屏时按住 Alt 显示放大镜，滚轮调整倍数。");
        Flag("放大镜中显示遮罩", nameof(_s.MagnifierMask));
        Flag("放大镜中显示边框", nameof(_s.MagnifierBorder));
        Flag("放大镜中显示锚点", nameof(_s.MagnifierAnchors));
    }
    private void ShortcutHintsPage()
    {
        var master = Flag("显示快捷键提示", nameof(_s.ShowShortcutHints));
        HintText("关闭后保留下方选择，快捷键仍可使用。");
        BindOptions(master,
            Flag("截屏提示条", nameof(_s.CaptureShortcutHints), "capture"),
            Flag("放大镜", nameof(_s.MagnifierHints), "magnifier"),
            Flag("标注与查看器工具栏", nameof(_s.ToolbarShortcutHints), "pen"),
            Flag("贴图菜单与鼠标穿透", nameof(_s.PinMenuShortcuts), "pin"),
            Flag("托盘图标与菜单", nameof(_s.TrayShortcutHints), "tray"),
            Flag("识别与翻译", nameof(_s.RecognitionShortcutHints), "ocr"),
            Flag("插件", nameof(_s.PluginShortcutHints), "plugin"));
    }

    private void NotificationPage()
    {
        var master = Flag("显示操作通知", nameof(_s.ShowToast));
        HintText("控制屏幕右下角的弹出通知。关闭后保留下方选择。");
        BindOptions(master,
            Flag("截屏与复制", nameof(_s.CopyToast), "copy"),
            Flag("复制颜色与坐标", nameof(_s.ColorToast), "magnifier"),
            Flag("另存为成功", nameof(_s.SaveAsToast), "save"),
            Flag("快速保存成功", nameof(_s.QuickSaveToast), "folder-fast"),
            Flag("贴图操作", nameof(_s.PinToast), "pin"),
            Flag("文字与二维码识别", nameof(_s.RecognitionToast), "ocr"),
            Flag("配置导入与导出", nameof(_s.ConfigurationToast), "document"),
            Flag("操作失败", nameof(_s.ErrorToast), "toast-error"),
            Flag("快捷键冲突", nameof(_s.HotkeyConflictToast), "keyboard-off"));
    }

    private static void BindOptions(FluentToggle master, params FluentToggle[] items)
    {
        void UpdateItems()
        {
            foreach (var item in items) item.Enabled = master.Checked;
        }
        master.CheckedChanged += (_, _) => UpdateItems();
        UpdateItems();
    }
    private void CaptureDisplayPage()
    {
        Number("边框宽度", nameof(_s.CaptureBorderWidth), 1, 10, "像素");
        ColorRow("遮罩颜色", nameof(_s.CaptureMaskColor));
        Number("遮罩不透明度", nameof(_s.MaskOpacity), 0, 200, "/ 255");
        Flag("显示锚点", nameof(_s.CaptureAnchors)); ColorRow("锚点描边颜色", nameof(_s.CaptureAnchorColor));
        Flag("显示全屏十字线", nameof(_s.ShowCrosshair));
    }
    private void CaptureBehaviorPage()
    {
        Choice("截屏框选后", nameof(_s.AfterSelection),
            ["仅编辑", "复制并继续编辑", "复制并退出截屏"],
            [SnipCompletion.Edit, SnipCompletion.CopyAndEdit, SnipCompletion.CopyAndExit]);
        HintText("快速截屏始终在框选后复制并退出，不受此设置影响。");
        Flag("保存后自动关闭截图窗口", nameof(_s.CloseCaptureAfterSave));
        Flag("自动检测窗口", nameof(_s.DetectWindows)); Flag("隐藏 1×1 提示", nameof(_s.HideOnePixelHint));
        Flag("自动检测界面元素", nameof(_s.DetectElements));
        HintText("鼠标指向元素时，向上滚动选择父元素，向下滚动选择子元素。");
        Flag("拖动选区时保持宽高比", nameof(_s.KeepSelectionAspectRatio));
        HintText("按住 Shift 可临时等比缩放。尺寸框中选定的比例始终锁定。");
        Flag("捕捉鼠标指针", nameof(_s.CaptureCursor)); Flag("完全禁用鼠标指针捕捉", nameof(_s.DisableCursorCapture));
        Flag("其他程序窗口激活时退出截屏", nameof(_s.ExitCaptureOnDeactivate));
        Choice("文字识别完成后", nameof(_s.CaptureOcrCompletion),
            ["显示结果", "自动复制全文", "自动复制全文并退出"], [OcrCompletion.Show, OcrCompletion.Copy, OcrCompletion.CopyAndExit]);
        var sound = MakeText((string)Value(nameof(_s.CaptureSound)), 0);
        sound.TextChanged += (_, _) => Set(nameof(_s.CaptureSound), sound.Text);
        var choose = new FluentButton(); StyleButton(choose, "更改"); choose.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog
            {
                Filter = UiText.T("WAV 音效|*.wav"),
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\Media",
                CheckFileExists = true
            };
            if (dialog.ShowDialog(this) == DialogResult.OK) sound.Text = dialog.FileName;
        };
        var play = new FluentButton(); StyleButton(play, "试听");
        play.Click += async (_, _) =>
        {
            play.Enabled = false;
            try { if (!await Services.PlaySoundAsync(sound.Text) && !IsDisposed) Toast.Error("无法播放音效，请选择有效的 WAV 文件。"); }
            finally { if (!play.IsDisposed) play.Enabled = true; }
        };
        var resetSound = new FluentButton(); StyleButton(resetSound, "恢复默认");
        resetSound.Click += (_, _) => sound.Clear();
        RowFill("截图音效文件", sound, play, choose, resetSound);
        HintText("留空使用内置截图提示音，自定义文件支持 WAV。");
        Flag("复制到剪贴板时播放音效", nameof(_s.SoundOnCopy)); Flag("保存截图时播放音效", nameof(_s.SoundOnSave));
    }
    private void ActionRow(string label, string action, string exit)
    {
        var values = new object[] { CaptureAction.Copy, CaptureAction.Pin, CaptureAction.QuickSave, CaptureAction.None };
        var chooser = MakeChooser(new[] { "复制到剪贴板", "贴到屏幕", "快速保存", "无操作" }, Array.IndexOf(values, Value(action)), i => Set(action, values[i]));
        var check = new FluentToggle { Text = UiText.T("然后退出截屏"), AutoSize = false, Width = Px(180), Height = Px(ControlH), Checked = (bool)Value(exit) };
        check.CheckedChanged += (_, _) => Set(exit, check.Checked);
        Row(label, chooser, check);
    }
    private void CaptureKeysPage()
    {
        Flag("禁用鼠标滚轮功能", nameof(_s.DisableCaptureWheel)); Flag("按 Esc 时弹出确认对话框", nameof(_s.ConfirmEscape));
        Flag("忽略其他程序模拟的复制命令", nameof(_s.IgnoreInjectedCopy));
        Flag("截屏时屏蔽左 Win 键", nameof(_s.BlockLeftWindows)); Flag("截屏时屏蔽右 Win 键", nameof(_s.BlockRightWindows));
        ActionRow("左键双击", nameof(_s.DoubleClickAction), nameof(_s.DoubleClickExit));
        ActionRow("中键单击", nameof(_s.MiddleClickAction), nameof(_s.MiddleClickExit));
        ActionRow("回车键", nameof(_s.EnterAction), nameof(_s.EnterExit));
        HintText("鼠标右键直接取消截图；Esc 按当前选项决定是否确认。");
    }
    private void PinDisplayPage()
    {
        Flag("窗口阴影", nameof(_s.PinShadow)); ColorRow("阴影颜色", nameof(_s.PinShadowColor));
        Number("默认不透明度", nameof(_s.PinOpacityPercent), 10, 100, "%");
        Number("最大窗口尺寸", nameof(_s.PinMaxSize), 100, 20000, "像素");
        Number("快速缩略图宽度", nameof(_s.ThumbnailWidth), 20, 1000, "像素");
        Number("快速缩略图高度", nameof(_s.ThumbnailHeight), 20, 1000, "像素");
    }
    private void PinBehaviorPage()
    {
        Flag("使用截屏时的位置", nameof(_s.PinAtCapturePosition));
        Number("可恢复的贴图数量", nameof(_s.PinHistoryLimit), 0, 100, "张");
        Flag("自动识别贴图中的文字", nameof(_s.PinAutoOcr));
        Value(nameof(_s.PinDirectTextSelection));
        Value(nameof(_s.PinTextModifier));
        Keys[] modifiers = [Keys.None, Keys.Control, Keys.Shift, Keys.Alt];
        var selected = _s.PinDirectTextSelection ? 0 : Math.Max(1, Array.IndexOf(modifiers, _s.PinTextModifier));
        var gesture = MakeChooser(["直接拖动", "Ctrl + 拖动", "Shift + 拖动", "Alt + 拖动"], selected, index =>
            Change(() =>
            {
                _s.PinDirectTextSelection = index == 0;
                if (index != 0) _s.PinTextModifier = modifiers[index];
            }));
        gesture.Width = Px(240);
        Row("贴图选字方式", gesture);
        HintText("直接拖动选字时，按住 Ctrl 拖动可移动贴图。设置辅助键选字后，直接拖动即可移动。关闭自动识别后，可右键选择“复制全部文字”。");
        Flag("使用鼠标滚轮缩放", nameof(_s.PinWheelZoom)); Flag("以鼠标指针为中心缩放", nameof(_s.PinZoomAtCursor));
        Flag("平滑缩放", nameof(_s.PinSmoothScaling)); Flag("缩略图接受重置操作", nameof(_s.ThumbnailAcceptReset));
        Flag("边框闪烁时使窗口半透明", nameof(_s.PinTranslucentFlash));
        Flag("切换分组时自动闪烁贴图", nameof(_s.FlashOnGroupSwitch));
        Flag("拖放操作时保留原始图", nameof(_s.KeepOriginalOnDrag));
        Flag("贴出新图片时闪烁", nameof(_s.FlashNewPin)); Flag("贴出新图片时激活", nameof(_s.ActivateNewPin));
        HintText("Alt+拖动可将图片拖到其他应用；右键可切换分组、缩略图和鼠标穿透。");
    }
    private void PinConversionPage()
    {
        Flag("文字转图片", nameof(_s.TextToImage)); Flag("总是忽略 HTML 格式", nameof(_s.IgnoreHtml));
        Number("页边距", nameof(_s.TextImageMargin), 0, 200, "像素"); Number("图片最大宽度", nameof(_s.TextImageMaxWidth), 100, 12000, "像素");
        FontRow("字体", nameof(_s.TextImageFont), nameof(_s.TextImageFontSize));
        ColorRow("背景颜色", nameof(_s.TextImageBackground)); ColorRow("文本颜色", nameof(_s.TextImageForeground));
        AddButton(_controlX, "预览文字贴图", () =>
        {
            using var image = TextImageRenderer.Render("预览\nAaOo012", null, _s);
            using var preview = new Form { Text = UiText.T("文字贴图预览"), ClientSize = image.Size, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false };
            preview.Controls.Add(new PictureBox { Image = image, Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom }); preview.ShowDialog(this);
        });
    }
    private void OutputFilePage()
    {
        Number("JPEG 图像质量", nameof(_s.JpegQuality), 30, 100);
        var pattern = MakeText((string)Value(nameof(_s.FileNamePattern)), FillWidth());
        var preview = MakeStatic(_s.ExpandFileName(DateTime.Now) + ".png");
        pattern.TextChanged += (_, _) => { Set(nameof(_s.FileNamePattern), pattern.Text); preview.Text = Services.ImageFileName(_s, ".png"); };
        Row("文件名", pattern); Row("预览", preview);
        Flag("记住上一次使用的图片扩展名", nameof(_s.RememberImageExtension));
        FolderRow("快速保存路径", nameof(_s.QuickSaveDirectory));
        AutoSaveSettings();
        HintText("命名支持 $yyyy$ $MM$ $dd$ $HH$ $mm$ $ss$ 和 $yyyy-MM-dd_HH-mm-ss$。");
    }

    private void AutoSaveSettings()
    {
        Check("自动保存", (bool)Value(nameof(_s.AutoSave)), enabled =>
        {
            Set(nameof(_s.AutoSave), enabled);
            ShowTab(_selected);
        });
        if (!_s.AutoSave) return;
        FolderRow("自动保存路径", nameof(_s.SaveDirectory));
        AutoSaveRetentionRow();
    }

    private void AutoSaveRetentionRow()
    {
        var mode = (AutoSaveRetentionMode)Value(nameof(_s.AutoSaveRetention));
        var count = MakeNumber(1, AppSettings.MaxAutoSaveCount, (int)Value(nameof(_s.AutoSaveKeepCount)), 140,
            value => Set(nameof(_s.AutoSaveKeepCount), value));
        var days = MakeNumber(1, AppSettings.MaxAutoSaveDays, (int)Value(nameof(_s.AutoSaveKeepDays)), 140,
            value => Set(nameof(_s.AutoSaveKeepDays), value));
        count.AccessibleName = "保留最新截图张数";
        days.AccessibleName = "保留天数";
        var countFrame = new FluentInputFrame(count) { Height = Px(ControlH) };
        var daysFrame = new FluentInputFrame(days) { Height = Px(ControlH) };
        var unit = MakeStatic("");
        unit.Location = new Point(countFrame.Width + Px(ControlGap), 0);
        var editor = new Panel { Height = Px(ControlH), BackColor = AppTheme.Current.Card };
        editor.Controls.AddRange([countFrame, daysFrame, unit]);

        void UpdateInputs(AutoSaveRetentionMode selection)
        {
            countFrame.Visible = selection == AutoSaveRetentionMode.Count;
            daysFrame.Visible = selection == AutoSaveRetentionMode.Days;
            editor.Visible = selection is AutoSaveRetentionMode.Count or AutoSaveRetentionMode.Days;
            unit.Text = UiText.T(selection == AutoSaveRetentionMode.Count ? "张" : "天", _s.DisplayLanguage);
            unit.Top = (editor.Height - unit.Height) / 2;
        }
        var chooser = MakeChooser(["全部保留", "按张数保留", "按天数保留"], (int)mode, index =>
        {
            var selection = (AutoSaveRetentionMode)index;
            Set(nameof(_s.AutoSaveRetention), selection);
            UpdateInputs(selection);
        });
        editor.Width = FillWidth() - chooser.Width - Px(ControlGap);
        Row("自动保存保留规则", chooser, editor);
        editor.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        UpdateInputs(mode);
        HintText("每次启动约两分钟后清理一次，仅删除此功能记录的自动保存截图。");
    }
    private void OutputClipboardPage()
    {
        Flag("截屏：同时复制 Windows Bitmap 格式", nameof(_s.CaptureBitmapClipboard));
        Flag("贴图：同时复制 Windows Bitmap 格式", nameof(_s.PinBitmapClipboard));
        HintText("始终保留 PNG 格式；Bitmap 用于兼容只接受位图的应用。");
        Flag("复制图片时同时复制 PNG 文件", nameof(_s.CopyImageAsFile));
        HintText("复制截图或贴图后，在文件资源管理器中按 Ctrl+V 保存 PNG 文件。");
    }
    private void HotkeysPage()
    {
        var enabled = (bool)Value(nameof(_s.HotkeysEnabled));
        Check("启用全局快捷键", enabled, value =>
        {
            Set(nameof(_s.HotkeysEnabled), value);
            RefreshHotkeyRows();
        });
        var recheck = new FluentButton();
        StyleButton(recheck, "重新检测");
        var summary = (Label)MakeStatic("");
        void UpdateSummary()
        {
            recheck.Enabled = _s.HotkeysEnabled && _s.RegisteredHotkeyCount.HasValue;
            var count = _s.HotkeysEnabled ? _s.HotkeyErrors.Count : 0;
            summary.AccessibleRole = count > 0 ? AccessibleRole.Alert : AccessibleRole.StaticText;
            summary.ForeColor = count > 0 ? AppTheme.Current.ErrorText : Ink;
            summary.Text = !_s.HotkeysEnabled ? UiText.T("全局快捷键已关闭") :
                count > 0 ? Localization.LanguageService.Format("{0} 个快捷键不可用", count) :
                _s.RegisteredHotkeyCount is int registered ? Localization.LanguageService.Format("已注册 {0} 个快捷键", registered) :
                UiText.T("正在检测…");
        }
        recheck.Click += (_, _) =>
        {
            recheck.Enabled = false;
            summary.Text = UiText.T("正在检测…");
            RecheckHotkeys?.Invoke();
        };
        _hotkeyRowUpdates.Add(UpdateSummary);
        UpdateSummary();
        SettingRow("快捷键状态", "keyboard", null, recheck, summary);
        HintText("截屏按「截屏 → 行为」中的设置执行。快速截屏直接复制并退出。");
        foreach (var (label, name, read) in HotkeyDefinitions.Items)
        {
            _sectionProperties.Add(name);
            HotkeyRow(name, label, () => read(_s), binding => Set(name, binding));
        }
        var commands = _plugins?.Commands ?? [];
        _pluginHotkeyIds = commands.Select(command => command.Id).ToArray();
        if (_plugins is { } plugins && commands.Count > 0)
        {
            _captions = true;
            _y += Px(SectionGap);
            Section("插件快捷键", () =>
            {
                foreach (var command in commands)
                    HotkeyRow(command.Id, command.Title.Get(Localization.LanguageService.CurrentLanguage),
                        () => plugins.Hotkey(command.Id), binding => plugins.SetHotkey(command.Id, binding), "plugin", command.Icon);
            });
        }
        HintText("点击「更改」录入快捷键，确认后生效。");
    }

    private void HotkeyRow(string id, string label, Func<Keys> read, Action<Keys> save, string? iconId = null, Image? icon = null)
    {
        var current = new HotkeyKeycaps();
        var errorText = (Label)MakeStatic("");
        errorText.AccessibleRole = AccessibleRole.Alert;
        errorText.ForeColor = AppTheme.Current.ErrorText;
        errorText.Font = _hintFont;
        errorText.UseMnemonic = false;
        errorText.Padding = new Padding(Px(18), 0, 0, 0);
        errorText.Paint += (_, e) =>
        {
            if (errorText.Text.Length == 0) return;
            var side = Math.Min(Px(13), errorText.ClientSize.Height);
            if (side < 4) return;
            var x = side / 2f;
            var y = errorText.ClientSize.Height / 2f;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new Pen(errorText.ForeColor, Math.Max(1, _ui));
            var radius = x - pen.Width;
            e.Graphics.DrawEllipse(pen, x - radius, y - radius, radius * 2, radius * 2);
            // Keep the dot clear of the ring regardless of the selected UI font.
            using var ink = new SolidBrush(errorText.ForeColor);
            var stroke = side * .13f;
            e.Graphics.FillRectangle(ink, x - stroke / 2, y - side * .26f, stroke, side * .30f);
            e.Graphics.FillEllipse(ink, x - stroke / 2, y + side * .13f, stroke, stroke);
        };
        var change = new FluentButton();
        StyleButton(change, "更改");
        void UpdateBinding()
        {
            current.SetBinding(read());
            var error = _s.HotkeysEnabled ? _s.HotkeyErrors.GetValueOrDefault(id) : null;
            errorText.Text = error == GlobalHotkeys.Occupied ? UiText.T("已被占用，请更换快捷键") : error ?? "";
            errorText.Visible = error != null;
            change.AccessibleName = $"{UiText.T("更改")} {UiText.T(label)} {current.Text}";
            change.AccessibleDescription = current.AccessibleDescription = errorText.Text;
            if (error != null && _focusConflict && change.CanFocus)
            {
                _focusConflict = false;
                change.Focus();
                _page.ScrollControlIntoView(change.Parent!);
            }
        }
        _hotkeyRowUpdates.Add(UpdateBinding);
        UpdateBinding();

        change.Click += (_, _) => EditHotkey(id, UiText.T(label), read(), save);
        SettingRow(label, iconId, icon, change, current, errorText);
    }

    internal void ShowHotkeyConflicts()
    {
        if (!IsHotkeysPage) SelectSubPage(ControlTab, 0);
        _focusConflict = true;
        RefreshHotkeyRows();
    }

    internal void RefreshHotkeyRows()
    {
        if (IsDisposed || Disposing || !IsHotkeysPage) return;
        foreach (var update in _hotkeyRowUpdates) update();
        if (_s.RegisteredHotkeyCount.HasValue) _focusConflict = false;
        ReflowPage();
    }

    internal void RecordHotkey(Keys binding)
    {
        if (_recordingBox is { Focused: true } box) box.Record(binding);
    }

    private bool IsHotkeyInUse(string id, Keys binding) =>
        HotkeyDefinitions.Items.Any(item => item.Name != id && item.Read(_s) == binding)
        || _plugins is { } plugins && plugins.Commands.Any(command => command.Id != id && plugins.Hotkey(command.Id) == binding);

    private void EditHotkey(string id, string label, Keys binding, Action<Keys> save)
    {
        HotkeyEditing?.Invoke(true);
        try
        {
            using var dialog = new FluentDialog
            {
                Text = label, Font = Font
            };
            var width = Px(340);
            var panel = dialog.CreateContent(Px(20));
            var title = new Label
            {
                Text = label, Font = _sectionFont, AutoSize = true, MaximumSize = new Size(width, 0),
                UseMnemonic = false, Padding = new Padding(Px(28), 0, 0, 0),
                Margin = new Padding(0, 0, 0, Px(14))
            };
            title.Paint += (_, e) => FluentIcons.Draw(e.Graphics, "keyboard",
                new Rectangle(0, (title.Height - Px(20)) / 2, Px(20), Px(20)), AppTheme.Current.Accent);
            dialog.EnableTitleDrag(title);
            var prompt = UiText.T("按下新快捷键，或按 Delete 清除。");
            var status = new Label
            {
                AutoSize = true, MaximumSize = new Size(width, 0), Font = _hintFont, ForeColor = Muted,
                Text = prompt, UseMnemonic = false, Margin = new Padding(0, Px(8), 0, Px(18)), AccessibleRole = AccessibleRole.StaticText
            };
            var box = _recordingBox = new HotkeyBox
            {
                Binding = binding, Size = new Size(width, Math.Max(Px(54), Font.Height + Px(22))),
                Margin = Padding.Empty, AccessibleDescription = prompt
            };
            var buttons = new FlowLayoutPanel
            {
                Width = width, Height = Px(ControlH), FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false, Margin = Padding.Empty
            };
            var confirm = new FluentButton { Enabled = false };
            var cancel = new FluentButton { DialogResult = DialogResult.Cancel };
            StyleButton(confirm, "确认");
            StyleButton(cancel, "取消");
            confirm.Margin = Padding.Empty;
            cancel.Margin = new Padding(0, 0, Px(8), 0);
            void ShowStatus(string message, bool error = false)
            {
                status.AccessibleRole = error ? AccessibleRole.Alert : AccessibleRole.StaticText;
                status.ForeColor = error ? AppTheme.Current.ErrorText : Muted;
                status.Text = box.AccessibleDescription = message;
                box.SetError(error);
            }
            box.GotFocus += (_, _) =>
            {
                if (box.Binding == binding) ShowStatus(prompt);
            };
            box.BindingChanged += candidate =>
            {
                var conflict = candidate != binding && candidate != Keys.None && IsHotkeyInUse(id, candidate);
                confirm.Enabled = candidate != binding && !conflict;
                ShowStatus(UiText.T(conflict ? "与其他功能重复，请重新输入。" :
                    confirm.Enabled ? "点击确认以保存更改。" : "当前绑定未改变。"), conflict);
            };
            confirm.Click += (_, _) =>
            {
                var candidate = box.Binding;
                if (candidate != Keys.None && IsHotkeyInUse(id, candidate))
                {
                    confirm.Enabled = false;
                    ShowStatus(UiText.T("与其他功能重复，请重新输入。"), true);
                    box.Focus();
                    return;
                }
                if (candidate != Keys.None && id != nameof(AppSettings.CopyCoordinatesHotkey) && HotkeyAvailable?.Invoke(candidate) == false)
                {
                    confirm.Enabled = false;
                    ShowStatus(UiText.T("组合键被占用或由系统保留，请重新输入。"), true);
                    box.Focus();
                    return;
                }
                try
                {
                    save(candidate);
                    dialog.DialogResult = DialogResult.OK;
                }
                catch (Exception ex)
                {
                    ShowStatus(ex.Message, true);
                }
            };
            buttons.Controls.AddRange([confirm, cancel]);
            panel.Controls.AddRange([title, box, status, buttons]);
            dialog.ConfigureActions(confirm, cancel, status);
            dialog.ActiveControl = box;
            dialog.ShowDialog(this);
        }
        finally
        {
            _recordingBox = null;
            HotkeyEditing?.Invoke(false);
            RefreshHotkeyRows();
        }
    }
    private static readonly (Keys Keys, string Label)[] PointerModifiers =
    [
        (Keys.None, "无"), (Keys.Control, "Ctrl"), (Keys.Alt, "Alt"), (Keys.Shift, "Shift"),
        (Keys.Control | Keys.Shift, "Ctrl+Shift"), (Keys.Control | Keys.Alt, "Ctrl+Alt")
    ];

    private Button ModifierChooser(Keys selected, Action<Keys> changed) =>
        MakeChooser(PointerModifiers.Select(item => item.Label).ToArray(),
            Math.Max(0, Array.FindIndex(PointerModifiers, item => item.Keys == selected)),
            index => changed(PointerModifiers[index].Keys));

    private void MousePage()
    {
        var actions = TrayCommand.ClickActions(_s, _plugins).ToList();
        var labels = actions.Select(item => item.Title).ToArray();
        void TrayAction(string label, string property)
        {
            int CurrentAction()
            {
                var current = (string)Value(property);
                return actions.FindIndex(item => item.Id == current);
            }
            var choice = MakeChooser(labels, CurrentAction, index => Set(property, actions[index].Id));
            if (CurrentAction() < 0) choice.Text = UiText.T("操作不可用");
            choice.Width = Px(260);
            choice.Name = property;
            Row(label, choice);
        }
        TrayAction("左键单击托盘图标", nameof(_s.TrayClickAction));
        TrayAction("左键双击托盘图标", nameof(_s.TrayDoubleClickAction));

        var opacityWarning = ConflictLabel();
        var gestures = Enum.GetValues<PointerGesture>();
        var rows = new List<(string Label, string Property, Label Warning)>();

        Button Modifier(string property) => ModifierChooser((Keys)Value(property), keys => SaveBinding(property, keys));
        Row("贴图缩放（滚轮 / +/-）", Modifier(nameof(_s.PinZoomModifiers)));
        Row("调整透明度（滚轮 / +/-）", Modifier(nameof(_s.PinOpacityModifiers)), opacityWarning);
        MouseRow("关闭贴图", nameof(_s.PinCloseMouse));
        MouseRow("重置贴图", nameof(_s.PinResetMouse));
        MouseRow("快速缩略图", nameof(_s.PinThumbnailMouse));
        MouseRow("复制全部文字", nameof(_s.PinCopyTextMouse));
        RefreshConflicts();
        HintText("冲突时按上方功能优先匹配；可在任意页面恢复当前分组默认值。");

        static Label ConflictLabel()
        {
            var warning = (Label)MakeStatic("");
            warning.AccessibleRole = AccessibleRole.Alert;
            warning.Visible = false;
            warning.TextChanged += (_, _) =>
            {
                warning.AccessibleName = warning.Text;
                warning.Visible = warning.Text.Length > 0;
            };
            return warning;
        }

        void MouseRow(string label, string property)
        {
            MouseBinding Read() => (MouseBinding)Value(property);
            var mod = ModifierChooser(Read().Modifiers, keys => SaveBinding(property, Read() with { Modifiers = keys }));
            mod.Width = Px(115);
            var action = MakeChooser(["无", "左键双击", "中键单击", "右键单击", "左键单击"],
                Array.IndexOf(gestures, Read().Gesture), i => SaveBinding(property, Read() with { Gesture = gestures[i] }));
            var warning = ConflictLabel();
            rows.Add((label, property, warning));
            Row(label, mod, MakeStatic("+"), action, warning);
        }

        void SaveBinding(string property, object value)
        {
            Set(property, value);
            RefreshConflicts();
            ReflowPage();
        }

        void RefreshConflicts()
        {
            opacityWarning.Text = _s.PinZoomModifiers == _s.PinOpacityModifiers
                ? UiText.T("缩放与透明度的按键重复，缩放优先。") : "";
            var firstActions = new Dictionary<MouseBinding, string>();
            foreach (var (label, property, warning) in rows)
            {
                var binding = (MouseBinding)Value(property);
                warning.Text = binding.Gesture != PointerGesture.None && !firstActions.TryAdd(binding, label)
                    ? Localization.LanguageService.Format("手势重复，优先执行“{0}”。", UiText.T(firstActions[binding])) : "";
            }
        }
    }
    private static void OpenFile(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (!File.Exists(path)) File.WriteAllText(path, "");
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { Toast.Error(UiText.T("打开文件失败：") + ex.Message); }
    }
}
