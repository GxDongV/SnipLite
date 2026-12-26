using System.Drawing.Drawing2D;

namespace SnipLite;

/// <summary>
/// Windows 11-style navigation and setting cards, bound directly to AppSettings.
/// </summary>
internal sealed partial class PreferencesForm : FluentWindow
{
    // ---- design tokens (96 dpi units) -------------------------------------
    private const int WinW = 960;
    private const int WinH = 720;
    private const int SidebarW = 182;
    private const int FooterH = 56;         // footer zone below the page
    private const int PagePad = 6;
    private int LabelW => Math.Clamp(ContentWidth() * 38 / Math.Max(1, Px(100)), 150, 244);
    private const int ControlGap = 12;
    private const int RowH = 54;
    private const int CheckH = 54;
    private const int CaptionH = 24;        // group caption
    private const int SectionGap = 22;      // between groups
    private const int HintH = 24;           // hint line
    private int ControlH => Math.Max(32, (int)Math.Ceiling(Font.Height / _ui) + 8);

    private static Color Page => AppTheme.Current.Window;
    private static Color Chrome => AppTheme.Current.Window;
    private static Color Line => AppTheme.Current.Border;
    private static Color Ink => AppTheme.Current.Text;
    private static Color Muted => AppTheme.Current.Muted;
    private static Color Hint => AppTheme.Current.Muted;
    private static Color Field => AppTheme.Current.Field;
    private static Color FieldEdge => AppTheme.Current.Border;
    private static readonly string[] TabIcons = { "settings", "palette", "capture", "pin", "output", "keyboard", "update", "about", "plugin", "history" };

    private readonly string[] _tabs = { "常规", "界面", "截屏", "贴图", "输出", "控制", "更新", "关于", "插件", "截屏历史" };
    internal const int PluginsTab = 8;
    internal const int HistoryTab = 9;
    internal const int ControlTab = 5;
    private static readonly int[] NavigationOrder = { 0, 1, 2, HistoryTab, 3, 4, 5, PluginsTab, 6, 7 };
    private readonly FluentSettingsLayout.NavigationButton[] _navigation = new FluentSettingsLayout.NavigationButton[TabIcons.Length];
    private readonly Dictionary<(int Page, int Subpage), (Point Scroll, int[] Focus)> _pagePositions = new();
    private (int Page, int Subpage)? _shownPage;

    private readonly AppSettings _s;
    private readonly ImageOpenWith _openWith;
    private Font? _interfaceFont;
    private Font? _sectionFont;
    private Font? _hintFont;
    private Font? _headingFont;
    private readonly Plugins.PluginManager? _plugins;
    public event Action? PluginRestartRequested;
    public event Action? AdministratorRestartReady;
    private sealed class BufferedPage : Panel
    {
        public BufferedPage() { DoubleBuffered = true; }
    }
    private Panel _page = null!;
    private Panel _layoutHeader = null!;
    private readonly Button _reset = new FluentButton();
    private readonly Dictionary<Control, Action<int, int>> _reflow = new();

    private float _ui = 1f;
    private int _selected;
    private int _startTab;
    private bool _captions;
    private int _groups;

    private int _y;          // current row top, page coordinates
    private int _labelX;     // x of the label column
    private int _controlX;   // x of the first control

    private bool _ready;
    private bool _buildingPage;
    private bool _resizing;
    private readonly System.Windows.Forms.Timer _resizePause = new() { Interval = 85 };
    private int _layoutWidth;
    private int _footerTop;

    /// <summary>Raised after an option changed, so the tray can re-apply hotkeys etc.</summary>
    public event Action? Applied;

    public PreferencesForm(AppSettings settings, int startTab = 0, Plugins.PluginManager? plugins = null, ImageOpenWith? openWith = null, CaptureHistory? history = null)
    {
        _s = settings;
        _history = history ?? new CaptureHistory();
        _openWith = openWith ?? ImageOpenWith.Current;
        _plugins = plugins;
        if (_plugins is not null) _plugins.Changed += RefreshPlugins;
        Localization.LanguageService.Configure(settings.DisplayLanguage);
        _startTab = startTab;

        Text = "SnipLite 首选项";
        Icon = AppIcon.Window;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Chrome;
        ApplyInterfaceFont();
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        DoubleBuffered = true;
        _resizePause.Tick += (_, _) => FinishResizeLayout();
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        StyleButton(_reset, "恢复默认");
        _reset.Click += (_, _) => ResetAll();

        for (var position = 0; position < NavigationOrder.Length; position++)
        {
            var index = NavigationOrder[position];
            var button = new FluentSettingsLayout.NavigationButton(TabIcons[index]) { TabIndex = position };
            button.Click += (_, _) => SelectTab(index);
            Controls.Add(_navigation[index] = button);
        }
        _reset.TabIndex = NavigationOrder.Length + 2;
        Controls.Add(_reset);
        AppTheme.Changed += ApplyTheme;
        Localization.LanguageService.Changed += RefreshLanguage;
    }

    private bool _languageRefreshPending;
    private void RefreshLanguage()
    {
        if (IsDisposed || !IsHandleCreated || _languageRefreshPending) return;
        _languageRefreshPending = true;
        BeginInvoke(() =>
        {
            _languageRefreshPending = false;
            if (IsDisposed) return;
            Text = UiText.T("SnipLite 首选项");
            StyleButton(_reset, "恢复默认");
            ShowTab(_selected);
        });
    }

    private void ApplyTheme()
    {
        if (IsDisposed) return;
        AppTheme.Apply(this);
        AppTheme.ApplyWindow(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _resizePause.Dispose();
            if (_plugins is not null) _plugins.Changed -= RefreshPlugins;
            AppTheme.Changed -= ApplyTheme;
            Localization.LanguageService.Changed -= RefreshLanguage;
        }
        try { base.Dispose(disposing); }
        finally
        {
            if (disposing)
            {
                _interfaceFont?.Dispose();
                _sectionFont?.Dispose();
                _hintFont?.Dispose();
                _headingFont?.Dispose();
            }
        }
    }

    private void ApplyInterfaceFont()
    {
        var previous = _interfaceFont;
        var section = _sectionFont;
        var hint = _hintFont;
        Font = _interfaceFont = InterfaceTypography.FromSettings(_s).CreateSettingsFont();
        _sectionFont = new Font(Font, Font.FontFamily.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular);
        _hintFont = new Font(Font.FontFamily, Math.Max(7, Font.SizeInPoints - 1.5f));
        _headingFont?.Dispose();
        _headingFont = new Font(Font.FontFamily, Font.Size + 10, FontStyle.Bold);
        previous?.Dispose();
        section?.Dispose();
        hint?.Dispose();
    }

    // ---------------------------------------------------------------- layout

    private int Px(int value) => (int)Math.Round(value * _ui);

    private int PageTop => TitleBar.Height + Px(65);
    private Rectangle PageRect() => new(
        Px(SidebarW + 22),
        PageTop,
        Math.Max(1, ClientSize.Width - Px(SidebarW + 44)),
        Math.Max(1, ClientSize.Height - PageTop - Px(FooterH)));

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Text = UiText.T("SnipLite 首选项");

        _ui = DeviceDpi / 96f;
        StyleButton(_reset, UiText.T("恢复默认", _s.DisplayLanguage));

        FluentSettingsLayout.SizeWindow(this, new Size(WinW, WinH), new Size(760, 520), initial: true);
        if (StartPosition == FormStartPosition.CenterScreen) CenterToScreen();
        _ready = true;
        ShowTab(Math.Clamp(_startTab, 0, _tabs.Length - 1));
        ApplyTheme();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        // No control should wear a focus highlight when the dialog appears:
        // the page is a read-then-adjust surface, not a form to be typed into.
        ActiveControl = null;
    }

    private void PlaceChrome()
    {
        var navTop = TitleBar.Height + Px(16);
        var navStep = Math.Clamp((ClientSize.Height - navTop - Px(48)) / _navigation.Length, 1, Px(40));
        for (var position = 0; position < NavigationOrder.Length; position++)
        {
            var index = NavigationOrder[position];
            var y = navTop + position * navStep;
            if (index is 6 or 7) y = Math.Max(y, ClientSize.Height - Px(128 - (index - 6) * 40));
            _navigation[index].Bounds = new Rectangle(Px(10), y, Px(SidebarW - 20), Math.Max(1, navStep - Px(4)));
        }
        var page = PageRect();
        _layoutHeader.Visible = IsLayoutPage;
        if (IsLayoutPage)
        {
            var height = Px(PagePad) * 2 + Px(SubPageTabsH) + Px(CaptionH) + Px(ToolbarPreviewH);
            _layoutHeader.Bounds = new Rectangle(page.X, page.Y, page.Width, height);
            page.Y += height;
            page.Height -= height;
        }
        _page.Bounds = page;

        var footer = ClientSize.Height - Px(FooterH);
        // With ResizeRedraw off, only the old and new footer strips need repainting.
        if (_footerTop != footer)
        {
            if (_footerTop > 0) Invalidate(new Rectangle(0, _footerTop, ClientSize.Width, Px(FooterH)));
            Invalidate(new Rectangle(0, footer, ClientSize.Width, Px(FooterH)));
            _footerTop = footer;
        }
        _reset.Bounds = new Rectangle(
            ClientSize.Width - Px(28) - _reset.Width,
            footer + Px(8),
            _reset.Width,
            Math.Max(Px(32), Font.Height + Px(8)));
    }

    protected override void OnResizeBegin(EventArgs e)
    {
        base.OnResizeBegin(e);
        _resizing = true;
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        _resizing = false;
        FinishResizeLayout();
        base.OnResizeEnd(e);
    }

    private void FinishResizeLayout()
    {
        if (!_resizePause.Enabled) return;
        _resizePause.Stop();
        if (!_ready || _buildingPage || IsDisposed || Disposing) return;
        // Returning to the original width only needs a scrollbar update.
        if (_layoutWidth == ContentWidth()) _page.PerformLayout();
        else ReflowPage();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);

        if (!_ready || _buildingPage || WindowState == FormWindowState.Minimized) return;

        var widthChanged = _page.Width != PageRect().Width;
        var defer = _resizing && WindowState == FormWindowState.Normal && (widthChanged || _resizePause.Enabled);
        _page.SuspendLayout();
        try
        {
            PlaceChrome();
            if (defer)
            {
                // Keep the viewport live but let a burst of mouse moves share one row layout.
                _resizePause.Stop();
                _resizePause.Start();
            }
            else if (widthChanged || _resizePause.Enabled) ReflowPage();
        }
        finally { _page.ResumeLayout(performLayout: !defer); }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        _ui = e.DeviceDpiNew / 96f;
        base.OnDpiChanged(e);
        if (!_ready) return;
        FluentSettingsLayout.SizeWindow(this, new Size(WinW, WinH), new Size(760, 520), initial: false);
        PlaceChrome();
        ReflowPage();
    }

    private void ReflowPage()
    {
        if (_buildingPage) return;
        _resizePause.Stop();
        // Resize existing controls in place so focus, edits, and pending updates survive.
        _page.SuspendLayout();
        try
        {
            var delta = 0;
            var width = ContentWidth();
            foreach (Control control in _page.Controls)
            {
                if (!_reflow.TryGetValue(control, out var layout))
                {
                    if (delta != 0) control.Top += delta;
                    continue;
                }
                var height = control.Height;
                layout(width, control.Top + delta);
                delta += control.Height - height;
            }
            if (delta != 0)
                _page.AutoScrollMinSize = new Size(0, Math.Max(0, _page.AutoScrollMinSize.Height + delta));
            _layoutWidth = width;
        }
        finally
        {
            _page.ResumeLayout();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            Close();
            return;
        }

        if (e.Control && e.KeyCode == Keys.Tab)
        {
            var position = Array.IndexOf(NavigationOrder, _selected);
            SelectTab(NavigationOrder[FluentSettingsLayout.NextTab(position, _tabs.Length, e.Shift)]);
            e.Handled = e.SuppressKeyPress = true;
            return;
        }

        base.OnKeyDown(e);
    }

    // ----------------------------------------------------------------- paint

    private Rectangle HeadingArea => new(PageRect().X, TitleBar.Height, PageRect().Width, PageTop - TitleBar.Height);

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        if (!_ready) return;

        var g = e.Graphics;
        var palette = AppTheme.Current;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var chrome = new SolidBrush(Chrome)) g.FillRectangle(chrome, e.ClipRectangle);
        using (var sidebar = new SolidBrush(palette.Sidebar)) g.FillRectangle(sidebar, 0, TitleBar.Height, Px(SidebarW), ClientSize.Height);
        if (e.ClipRectangle.IntersectsWith(HeadingArea))
        {
            TextRenderer.DrawText(g, UiText.T(_tabs[_selected], _s.DisplayLanguage), _headingFont,
                new Rectangle(PageRect().X + Px(PagePad), TitleBar.Height + Px(12), PageRect().Width, Px(44)), Ink, TextFormatFlags.VerticalCenter);
        }

        if (e.ClipRectangle.Bottom < ClientSize.Height - Px(FooterH)) return;
        TextRenderer.DrawText(g, AppInfo.Version, Font, new Rectangle(Px(24), ClientSize.Height - Px(34), Px(130), Px(20)), Hint);
        var footerY = ClientSize.Height - Px(FooterH) + Px(13);
        FluentIcons.Draw(g, "check", new Rectangle(PageRect().X + Px(6), footerY, Px(17), Px(17)), palette.Accent);
        var themeText = palette.HighContrast ? "跟随 Windows · 高对比度" : palette.Dark ? "跟随 Windows · 深色" : "跟随 Windows · 浅色";
        TextRenderer.DrawText(g, UiText.T(themeText, _s.DisplayLanguage), Font,
            new Rectangle(PageRect().X + Px(30), footerY - Px(2), Px(260), Px(23)), Muted, TextFormatFlags.VerticalCenter);
    }

    /// <summary>Switch pages from outside (the tray "帮助" entry opens 关于).</summary>
    public void SelectTab(int index)
    {
        if (!_ready)
        {
            _startTab = index;
            return;
        }

        index = Math.Clamp(index, 0, _tabs.Length - 1);
        if (index != _selected) ShowTab(index);
    }
    internal void SelectSubPage(int tab, int sub) { _subPages[tab] = sub; ShowTab(tab); }

    private int[] FocusPath()
    {
        Control parent = _layoutHeader.ContainsFocus ? _layoutHeader : _page;
        if (!parent.ContainsFocus) return [];
        var path = new List<int> { parent == _layoutHeader ? 1 : 0 };
        while (parent.Controls.Cast<Control>().FirstOrDefault(child => child.ContainsFocus) is { } focused)
        {
            path.Add(parent.Controls.IndexOf(focused));
            parent = focused;
        }
        return path.ToArray();
    }

    private bool RestoreFocus(int[] path)
    {
        Control target = path[0] == 1 ? _layoutHeader : _page;
        foreach (var index in path.Skip(1))
        {
            if (index >= target.Controls.Count) return false;
            target = target.Controls[index];
        }
        return target.CanSelect && target.Focus();
    }
    internal void RefreshPlugins()
    {
        if (!_ready || IsDisposed || !IsHandleCreated) return;
        // Enable switches can raise Changed while their CheckedChanged event is still running.
        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            if (_selected == PluginsTab || IsLayoutPage || IsTrayMenuPage || (_selected == ControlTab && !IsHotkeysPage))
                ShowTab(_selected);
            if (!IsHotkeysPage) return;
            var commands = _plugins?.Commands ?? [];
            if (_pluginHotkeyIds.SequenceEqual(commands.Select(command => command.Id)))
            {
                RefreshHotkeyRows();
                return;
            }
            ShowTab(_selected);
        });
    }

    // ----------------------------------------------------------------- pages

    private void ShowTab(int index)
    {
        if (!_ready) return;

        var oldPage = _page;
        var oldHeader = _layoutHeader;
        var restoreFocus = _shownPage.HasValue && (_page.ContainsFocus || _layoutHeader.ContainsFocus);
        if (_shownPage is { } previous)
        {
            var position = _page.AutoScrollPosition;
            var focus = FocusPath();
            if (focus.Length == 0 && _pagePositions.TryGetValue(previous, out var saved)) focus = saved.Focus;
            _pagePositions[previous] = (new Point(-position.X, -position.Y), focus);
        }
        _selected = index;
        _shownPage = (index, _subPages[index]);
        // Add behind the current panels so controls acquire their real DPI, fonts and
        // handles without moving or dismantling the visible (possibly scrolled) page.
        _page = new BufferedPage { BackColor = Page, AutoScroll = true, TabIndex = NavigationOrder.Length + 1 };
        _layoutHeader = new BufferedPage { Visible = false, TabIndex = NavigationOrder.Length };
        var hasPosition = _pagePositions.TryGetValue(_shownPage.Value, out var state);
        try
        {
            _buildingPage = true;
            try
            {
                PlaceChrome();
                Controls.Add(_page);
                Controls.Add(_layoutHeader);
                BuildSelectedPage(index);
            }
            finally { _buildingPage = false; }
            ReflowPage();
            if (hasPosition) _page.AutoScrollPosition = state.Scroll;
            _page.BringToFront();
            if (IsLayoutPage) _layoutHeader.BringToFront();
        }
        finally
        {
            oldPage?.Dispose();
            oldHeader?.Dispose();
        }
        for (var i = 0; i < _navigation.Length; i++)
        {
            _navigation[i].Text = _navigation[i].AccessibleName = UiText.T(_tabs[i], _s.DisplayLanguage);
            _navigation[i].Selected = i == index;
        }
        _reset.Visible = index <= 5;
        if (restoreFocus && !(hasPosition && state.Focus.Length > 0 && RestoreFocus(state.Focus)))
        {
            if (!_layoutHeader.SelectNextControl(null, true, true, true, false)
                && !_page.SelectNextControl(null, true, true, true, false))
                _navigation[index].Focus();
        }
        if (hasPosition && restoreFocus) _page.AutoScrollPosition = state.Scroll;
        Invalidate(true);
    }

    private void BuildSelectedPage(int index)
    {
        _sectionProperties.Clear();
        _hotkeyRowUpdates.Clear();
        _reflow.Clear();

        _page.SuspendLayout();
        _layoutHeader.SuspendLayout();

        _y = Px(PagePad);
        _labelX = Px(PagePad);
        _controlX = _labelX + Px(LabelW + ControlGap);
        _groups = 0;

        // Pages with a single group need no caption repeating the tab name.
        _captions = index is 0 or 1 or 4;

        switch (index)
        {
            case 0: BuildGeneral(); break;
            case 1: BuildInterface(); break;
            case 2: BuildCapture(); break;
            case 3: BuildPin(); break;
            case 4: BuildOutput(); break;
            case ControlTab: BuildControl(); break;
            case 6: BuildUpdate(); break;
            case HistoryTab: BuildHistory(); break;
            case PluginsTab: SubPages(new[] { "已安装插件", "发现插件" }, PluginsPage, PluginCatalogPage); break;
            default: BuildAbout(); break;
        }

        _page.ResumeLayout();
        _layoutHeader.ResumeLayout();
        UiText.Apply(_page, _s.DisplayLanguage);
        AppTheme.Apply(_page);
        if (IsLayoutPage)
        {
            UiText.Apply(_layoutHeader, _s.DisplayLanguage);
            AppTheme.Apply(_layoutHeader);
        }
    }

    private void BuildGeneral() => SubPages(new[] { "常规", "布局", "托盘菜单" }, () => { _captions = true; GeneralPage(); }, LayoutPage, TrayMenuPage);
    private void BuildInterface() => SubPages(new[] { "常规", "放大镜" }, InterfacePage, MagnifierPage);
    private void BuildCapture() => SubPages(new[] { "显示", "行为", "按键" }, CaptureDisplayPage, CaptureBehaviorPage, CaptureKeysPage);
    private void BuildPin() => SubPages(new[] { "显示", "行为", "转换" }, PinDisplayPage, PinBehaviorPage, PinConversionPage);
    private void BuildOutput() => SubPages(new[] { "文件", "剪贴板" }, OutputFilePage, OutputClipboardPage);
    private void BuildControl() => SubPages(new[] { "全局快捷键", "鼠标" }, HotkeysPage, MousePage);
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Func<Task<(string Tag, Version Version)>> CheckRelease { get; init; } = ReleaseUpdates.CheckAsync;

    private void BuildUpdate()
    {
        Row("当前版本", MakeStatic(AppInfo.Version));
        Row("发布版本", MakeWebLink(AppInfo.ReleasesUrl));
        var status = MakeStatic("");
        status.Name = "updateStatus";
        var check = new FluentButton();
        var download = new FluentButton();
        string Local(string text) => UiText.T(text, _s.DisplayLanguage);
        StyleButton(check, Local("检查更新"));
        StyleButton(download, Local("下载安装包"));
        download.Enabled = false;
        Row("检查更新", check, download);
        Row("更新状态", status);

        (string Tag, Version Version)? release = null;
        check.Click += async (_, _) =>
        {
            check.Enabled = download.Enabled = false;
            status.Text = Local("正在检查更新…");
            try
            {
                var latest = await CheckRelease();
                if (status.IsDisposed) return;
                release = latest;
                var current = Version.Parse(AppInfo.Version.Split('-')[0]);
                download.Enabled = latest.Version > current ||
                    latest.Version == current && AppInfo.Version.Contains('-');
                status.Text = download.Enabled ? $"{Local("发现新版本")} {latest.Tag}" : Local("已是最新版本");
            }
            catch (Exception ex)
            {
                AppLog.Write("检查更新失败", ex);
                if (!status.IsDisposed) status.Text = Local("检查更新失败，请重试");
            }
            finally { if (!check.IsDisposed) check.Enabled = true; }
        };

        download.Click += async (_, _) =>
        {
            if (release is not { } latest) return;
            var file = $"SnipLite-{latest.Tag[1..]}-win-x64-setup.exe";
            using var dialog = new SaveFileDialog { FileName = file, Filter = "Windows installer|*.exe", AddExtension = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            check.Enabled = download.Enabled = false;
            status.Text = Local("正在下载安装包…");
            try
            {
                await ReleaseUpdates.DownloadAsync(latest.Tag, file, dialog.FileName);
                if (!status.IsDisposed) status.Text = Local("已保存安装包，请退出 SnipLite 后运行安装程序");
            }
            catch (Exception ex)
            {
                AppLog.Write("下载更新失败", ex);
                if (!status.IsDisposed) status.Text = Local("下载失败，请重试");
            }
            finally { if (!check.IsDisposed) check.Enabled = download.Enabled = true; }
        };
    }
    private void BuildAbout()
    {
        Row("程序", MakeStatic("SnipLite " + AppInfo.Version + " · GxDongV"));
        var community = MakeWebLink(AppInfo.QqGroupUrl, UiText.T("QQ 加群", _s.DisplayLanguage) + " · " + AppInfo.QqGroupNumber);
        SettingRow("交流讨论", "feedback", null, community);
        var executable = MakeText(AppInfo.LauncherPath, FillWidth()); executable.ReadOnly = true; Row("程序文件", executable);
        Row("运行环境", MakeStatic(".NET 10 · WinForms")); Row("识别引擎", MakeStatic("SimdPaddleOCR · ZXing.Net"));
        Row("GitHub 项目", MakeWebLink(AppInfo.RepositoryUrl));
        Row("问题反馈", MakeWebLink(AppInfo.IssuesUrl));
        var license = new LinkLabel { Text = "MPL 2.0 / Notices", AutoSize = true,
            LinkColor = _s.Accent, BackColor = Page, Cursor = Cursors.Hand, TabStop = true };
        license.LinkClicked += (_, _) => LicenseNotices.Show(this);
        Row("开源许可证", license);
        HintText("截图、贴图、标注、文字与二维码识别均在本机处理。");
    }

    private LinkLabel MakeWebLink(string url, string? caption = null)
    {
        var link = new LinkLabel
        {
            Text = caption ?? url, AccessibleName = caption, AutoSize = false, AutoEllipsis = true,
            Size = new Size(FillWidth(), Px(24)), TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Page, LinkColor = _s.Accent, ActiveLinkColor = _s.Accent,
            VisitedLinkColor = _s.Accent, LinkBehavior = LinkBehavior.HoverUnderline,
            Cursor = Cursors.Hand, TabStop = true
        };
        link.LinkClicked += (_, _) =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { AppLog.Write("打开项目网址失败", ex); Toast.Error(UiText.T("无法打开浏览器，请手动访问：") + url); }
        };
        return link;
    }
    // ------------------------------------------------------------- sections

    /// <summary>Width of the page's content column.</summary>
    // Keep two-column forms readable. Layout's single-column switches fit the viewport.
    private int ContentWidth() => Math.Max(1, PageRect().Width - Px(PagePad * 2) - SystemInformation.VerticalScrollBarWidth);

    /// <summary>Width left for a field that starts in the control column.</summary>
    private int FillWidth() => ContentWidth() - Px(LabelW + ControlGap + 16);

    /// <summary>
    /// A named group of rows. Pages with more than one group show a caption and
    /// breathe a little; single-group pages start straight at the page padding.
    /// </summary>
    private void Section(string title, Action content)
    {
        if (_groups++ > 0) _y += Px(SectionGap);

        if (_captions)
        {
            var heading = new Label
            {
                Text = title,
                Font = _sectionFont,
                AutoSize = false,
                Bounds = new Rectangle(_labelX, _y, ContentWidth(), Math.Max(Px(20), _sectionFont!.Height)),
                ForeColor = Muted,
                BackColor = Page,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _page.Controls.Add(heading);
            _reflow.Add(heading, (width, top) => heading.SetBounds(heading.Left, top, width, heading.Height));

            _y += Math.Max(Px(CaptionH), _sectionFont!.Height + Px(4));
        }

        content();
    }

    // --------------------------------------------------------------- helpers

    private void Change(Action apply)
    {
        apply();
        Persist();
    }

    private void Persist()
    {
        Localization.LanguageService.Configure(_s.DisplayLanguage);
        _s.Save();
        Applied?.Invoke();
    }

    private async Task<bool> ApplyStartupAsync(bool enabled, bool administrator)
    {
        Enabled = false;
        try
        {
            var applied = await Task.Run(() => Startup.TryApply(enabled, administrator));
            if (!applied && !IsDisposed) Toast.Error(UiText.T("开机启动设置未修改。"));
            return applied;
        }
        finally { if (!IsDisposed) Enabled = true; }
    }

    private async Task EnableAdministratorStartupAsync()
    {
        var restartPending = false;
        Enabled = false;
        try
        {
            var result = await Task.Run(Startup.EnableAdministratorStartupAndRestart);
            if (result == Startup.AdministratorRestartResult.StartupFailed)
            {
                if (!IsDisposed)
                {
                    Toast.Error(UiText.T("开机启动设置未修改。"));
                    ShowTab(_selected);
                }
                return;
            }

            Change(() =>
            {
                _s.StartWithWindows = true;
                _s.StartAsAdministrator = true;
            });
            restartPending = result == Startup.AdministratorRestartResult.RestartStarted;
            if (restartPending)
                AdministratorRestartReady?.Invoke();
            else if (!IsDisposed)
            {
                Toast.Error(UiText.T("管理员开机启动已开启，请手动以管理员身份重新启动。"));
                ShowTab(_selected);
            }
        }
        finally { if (!restartPending && !IsDisposed) Enabled = true; }
    }

    private async void ResetAll()
    {
        var defaults = AppSettings.Reset();
        if (_sectionProperties.Contains(nameof(_s.StartWithWindows)) && !await ApplyStartupAsync(defaults.StartWithWindows, defaults.StartAsAdministrator)) return;
        if (IsDisposed) return;
        foreach (var name in _sectionProperties)
        {
            var property = typeof(AppSettings).GetProperty(name)!;
            property.SetValue(_s, property.GetValue(defaults));
        }
        ApplyInterfaceFont();
        Toast.Notifications = _s.ShowToast;
        Persist();
        ShowTab(_selected);
    }
    private FluentSettingRow Row(string label, params Control[] controls) => SettingRow(label, null, null, controls);

    private FluentSettingRow SettingRow(string label, string? iconId, Image? icon, params Control[] controls) =>
        AddSettingRow(label, iconId, icon, false, controls);

    private FluentSettingRow AddSettingRow(string label, string? iconId, Image? icon, bool fillFirst, Control[] controls)
    {
        var card = NewSettingRow(Px(RowH));
        Label? title = null;
        if (label.Length > 0)
        {
            AddRowIcon(card, label, iconId, icon);
            title = new Label { Text = label, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Ink, BackColor = Color.Transparent };
            card.Controls.Add(title);
        }
        var fields = new (Control Control, int Width)[controls.Length];
        for (var i = 0; i < controls.Length; i++)
        {
            var original = controls[i];
            if (string.IsNullOrEmpty(original.AccessibleName)) original.AccessibleName = label;
            var control = original is TextBoxBase or NumericUpDown ? new FluentInputFrame(original) { Height = Px(ControlH) } : original;
            if (string.IsNullOrEmpty(control.AccessibleName)) control.AccessibleName = label;
            card.Controls.Add(control);
            fields[i] = (control, control.Width);
        }
        var stretch = fillFirst || controls.Length == 1 && controls[0] is (TextBoxBase or LinkLabel { AutoSize: false });
        void Layout(int width, int top) => FluentSettingsLayout.LayoutRow(card, title, fields, width, Px(LabelW + ControlGap), _ui, stretch, top);
        _reflow[card] = Layout;
        Layout(ContentWidth(), card.Top);
        // Empty auto-sized fields gain their footprint when an asynchronous result arrives.
        foreach (var field in controls.OfType<Label>().Where(field => field.AutoSize))
            field.TextChanged += (_, _) =>
            {
                if (_ready && !IsDisposed && !Disposing && _reflow.ContainsKey(card)) ReflowPage();
            };
        _y += card.Height + Px(6);
        return card;
    }

    private FluentSettingRow NewSettingRow(int height)
    {
        var row = new FluentSettingRow { Bounds = new Rectangle(_labelX, _y, ContentWidth(), height) };
        _page.Controls.Add(row);
        _reflow.Add(row, (width, top) => row.SetBounds(row.Left, top, width, row.Height));
        return row;
    }

    private void AddRowIcon(Control row, string label, string? iconId = null, Image? pluginIcon = null)
    {
        iconId ??= FluentIcons.ForLabel(label);
        if (iconId is null && pluginIcon is null) return;
        var icon = new Panel
        {
            Name = iconId ?? "plugin",
            Bounds = new Rectangle(Px(15), (row.Height - Px(20)) / 2, Px(20), Px(20)),
            BackColor = AppTheme.Current.Card
        };
        icon.Paint += (_, e) =>
        {
            if (pluginIcon is not null) Plugins.PluginIcon.Draw(e.Graphics, pluginIcon, icon.ClientRectangle, Ink);
            else if (iconId is not null) FluentIcons.Draw(e.Graphics, iconId, icon.ClientRectangle, Ink);
        };
        row.Controls.Add(icon);
    }

    /// <summary>A row whose first control stretches to fill the remaining width.</summary>
    private void RowFill(string label, Control fill, params Control[] trailing)
    {
        AddSettingRow(label, null, null, true, [fill, .. trailing]);
    }

    private void Check(string text, bool value, Action<bool> onChange, string? iconId = null, Image? pluginIcon = null)
    {
        var card = NewSettingRow(Px(CheckH));
        AddRowIcon(card, text, iconId, pluginIcon);
        var box = new FluentToggle
        {
            Text = text,
            AutoSize = false,
            Bounds = new Rectangle(Px(48), Px(8), card.Width - Px(62), card.Height - Px(16)),
            BackColor = AppTheme.Current.Card,
            ForeColor = Ink,
            Checked = value
        };

        box.CheckedChanged += (_, _) => onChange(box.Checked);

        card.Controls.Add(box);
        box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _y += Px(CheckH + 6);
    }

    private void AddLabel(string text, int x, int y, int width)
    {
        _page.Controls.Add(new Label
        {
            Text = text,
            AutoSize = false,
            Bounds = new Rectangle(x, y, Px(width), Px(RowH)),
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Ink,
            BackColor = Page
        });
    }

    private void HintText(string text)
    {
        _y += Px(4);
        text = UiText.T(text, _s.DisplayLanguage);
        var hint = new Label
        {
            Text = text,
            Font = _hintFont,
            AutoSize = false,
            Location = new Point(_labelX, _y),
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Hint,
            BackColor = Page
        };
        _page.Controls.Add(hint);
        void Layout(int width, int top) => hint.SetBounds(hint.Left, top, width, Math.Max(Px(22), FluentSettingsLayout.TextHeight(hint, width) + Px(4)));
        _reflow.Add(hint, Layout);
        Layout(ContentWidth(), hint.Top);
        _y += hint.Height + Px(2);
    }

    private static Control MakeStatic(string text) => new Label
    {
        Text = text,
        AutoSize = true,
        ForeColor = Ink,
        BackColor = Color.Transparent,
        Margin = Padding.Empty
    };

    /// <summary>A themed selection field shared with the capture toolbar.</summary>
    private Button MakeChooser(string[] options, int selected, Action<int> onChange)
        => StyleChooser(FluentChooser.Create(options, selected, onChange, IsLanguageList(options)));

    private Button MakeChooser(string[] options, Func<int> selected, Action<int> onChange)
        => StyleChooser(FluentChooser.Create(options, selected, onChange, IsLanguageList(options)));

    private static bool IsLanguageList(string[] options) => options.SequenceEqual(new[] { UiText.T("跟随系统") }
        .Concat(Localization.LanguageService.Languages.Select(l => l.NativeName)));

    private Button StyleChooser(Button button)
    {
        button.Size = new Size(Px(190), Px(ControlH));
        return button;
    }

    private NumericUpDown MakeNumber(int min, int max, int value, int width, Action<int> onChange)
    {
        var number = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            Width = Px(width),
            BackColor = Field,
            ForeColor = Ink,
            TextAlign = HorizontalAlignment.Right
        };

        number.ValueChanged += (_, _) => onChange((int)number.Value);

        return number;
    }

    private TextBox MakeText(string value, int width) => new()
    {
        Text = value,
        Width = width,
        BackColor = Field,
        ForeColor = Ink,
        BorderStyle = BorderStyle.FixedSingle
    };

    private void StyleButton(Button button, string text)
    {
        text = UiText.T(text, _s.DisplayLanguage);
        button.Text = text;
        button.AutoSize = false;
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = Field;
        button.ForeColor = Ink;
        button.FlatAppearance.BorderColor = FieldEdge;
        button.FlatAppearance.MouseOverBackColor = AppTheme.Current.Hover;
        button.FlatAppearance.MouseDownBackColor = AppTheme.Current.AccentSoft;
        button.Height = Px(ControlH);
        using var metrics = IsHandleCreated ? CreateGraphics() : null;
        var measured = metrics is null ? TextRenderer.MeasureText(text, Font) : TextRenderer.MeasureText(metrics, text, Font);
        button.Width = measured.Width + Px(28);
    }

    private void AddButton(int x, string text, Action action)
    {
        var button = new FluentButton();
        StyleButton(button, text);
        button.Bounds = new Rectangle(x, _y, button.Width, Px(28));
        button.Click += (_, _) => action();

        _page.Controls.Add(button);
        _y += Px(RowH + 2);
    }

    private static string Hex(Color color) =>
        "#" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");

    private void Open(string path, bool revealFile)
    {
        try
        {
            if (revealFile)
            {
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
                return;
            }

            Directory.CreateDirectory(path);
            System.Diagnostics.Process.Start("explorer.exe", path);
        }
        catch
        {
        }
    }
}
