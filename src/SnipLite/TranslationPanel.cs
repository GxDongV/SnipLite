using System.Drawing.Drawing2D;

namespace SnipLite;

/// <summary>A single options row below the unchanged annotation toolbar.</summary>
internal sealed class TranslationPanel : UserControl
{
    private Color Surface => Dock == DockStyle.Top ? AppTheme.Current.Window : AppTheme.Current.Card;
    private FluentToolbarButton? _close;

    internal void DockInPreview(Action close)
    {
        Dock = DockStyle.Top;
        _close = MakeIconButton("Esc 关闭", close, "close");
        _tips.SetToolTip(_close, UiText.T("Esc 关闭"));
        ApplyTheme();
        PerformLayout();
    }
    private static Color Ink => AppTheme.Current.Text;
    private readonly Color _accent;
    private readonly Button _providerButton;
    private readonly Button _source;
    private readonly Button _target;
    private readonly Button _swap;
    private readonly FluentToolbarButton _view;
    private readonly Button _copy;
    private readonly Button _retry;
    private readonly Label _status;
    private readonly List<ContextMenuStrip> _menus = new();
    private readonly float _scale;
    private float _revealProgress = 1;
    private readonly Font _contentFont;
    private readonly ToolTip _tips = new();
    private string _originalText = "";
    private Func<string>? _statusText;

    public string SourceLanguage { get; private set; }
    public string TargetLanguage { get; private set; }
    public string? DetectedLanguage { get; private set; }
    public string ResultText { get; private set; } = "";
    public bool ShowOriginal { get; private set; }
    public TranslationProviderKind Provider { get; private set; }
    private bool AllowAutoSource => Provider != TranslationProviderKind.MyMemory;
    public event Action<bool>? LanguagesChanged;
    public event Action<TranslationProviderKind>? ProviderRequested;
    public event Action? ViewChanged;
    public event Action? RetryRequested;
    public event Action<ContextMenuStrip>? MenuOpening;
    private int Px(int value) => (int)Math.Round(value * _scale);

    public TranslationPanel(float scale, string source, string target, Color? accent = null, TranslationProviderKind provider = TranslationProviderKind.Google, InterfaceTypography? typography = null)
    {
        _scale = scale; _accent = accent ?? AnnotationBar.DefaultAccent;
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        AutoScaleMode = AutoScaleMode.None; BackColor = Color.Transparent; ForeColor = Ink;
        Cursor = Cursors.Default; DoubleBuffered = true;
        _contentFont = (typography ?? InterfaceTypography.Default).CreatePixelFont(scale);
        Font = _contentFont;
        SourceLanguage = TranslationLanguages.Normalize(source, true, "en");
        TargetLanguage = TranslationLanguages.Normalize(target, false, "zh-CN");
        _source = MakeDropdown("源语言", () => ShowLanguages(true));
        _target = MakeDropdown("目标语言", () => ShowLanguages(false));
        _swap = MakeIconButton("交换源语言和目标语言", SwapLanguages, "swap");
        _tips.SetToolTip(_swap, UiText.T("交换源语言和目标语言"));
        _view = MakeIconButton("切换原文 / 译文", ToggleView, "eye");
        _copy = MakeIconButton("复制识别文字", CopyText, "copy");
        _retry = MakeIconButton("重新翻译", () => RetryRequested?.Invoke(), "update");
        _tips.SetToolTip(_retry, UiText.T("重新翻译"));
        _providerButton = MakeDropdown("翻译服务", ShowProviders);
        _status = new Label { BackColor = Surface, ForeColor = AppTheme.Current.Muted, Font = _contentFont, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        Controls.Add(_status);
        Width = Px(680);
        Height = Math.Max(Px(AnnotationBar.SecondaryRowHeight), (int)Math.Ceiling(_contentFont.Size * 1.4f) + Px(10));
        SetProvider(provider); SetBusy(() => UiText.T("正在识别…"));
        AppTheme.Changed += ApplyTheme;
        Localization.LanguageService.Changed += RefreshLanguage;
    }

    private void RefreshLanguage()
    {
        if (IsDisposed) return;
        CloseMenus();
        foreach (var button in Controls.OfType<Button>())
            if (button.Tag is string source) button.AccessibleName = UiText.T(source);
        UpdateLanguages();
        UpdateProviderLabel();
        if (_close is not null) _tips.SetToolTip(_close, UiText.T("Esc 关闭"));
        _tips.SetToolTip(_swap, UiText.T("交换源语言和目标语言"));
        _tips.SetToolTip(_retry, UiText.T("重新翻译"));
        if (_statusText is not null) { _status.Text = _statusText(); _tips.SetToolTip(_status, _status.Text); }
        RefreshView();
    }

    private void ApplyTheme()
    {
        if (IsDisposed) return;
        ForeColor = Ink;
        foreach (var button in Controls.OfType<Button>())
        {
            button.BackColor = button is FluentButton ? AppTheme.Current.Field : Surface;
            button.ForeColor = Ink;
            button.Invalidate();
        }
        _status.BackColor = Surface;
        _status.ForeColor = AppTheme.Current.Muted;
        RefreshView(); Invalidate();
    }

    private FluentToolbarButton MakeIconButton(string label, Action click, string icon)
    {
        var button = new FluentToolbarButton
        {
            IconId = icon,
            Accent = _accent,
            BackdropColor = () => Surface,
            Cursor = Cursors.Hand,
            Tag = label,
            AccessibleName = UiText.T(label)
        };
        button.Click += (_, _) => click();
        Controls.Add(button);
        return button;
    }

    private Button MakeDropdown(string label, Action click)
    {
        var button = FluentChooser.CreateButton(_ => click(), () => Surface);
        button.Font = _contentFont;
        button.Tag = label;
        button.AccessibleName = UiText.T(label);
        button.Cursor = Cursors.Hand;
        Controls.Add(button);
        return button;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (_status is null) return;
        var compact = _close is not null && Width < Px(680);
        var button = compact ? Px(28) : Math.Max(Px(AnnotationBar.RowButtonSize), Height - Px(10));
        var x = Px(_close is null ? 5 : 6); var y = (Height - button) / 2; var gap = Px(compact ? 2 : 6);
        var right = Width - x;
        if (_close is not null)
        {
            _close.SetBounds(right - button, y, button, button);
            right = _close.Left - gap;
        }
        var dropdownWidth = Math.Clamp((right - x - button * 4 - gap * 5 - Px(20) - Px(72)) / 3, 1, Px(120));
        var sourceWidth = dropdownWidth;
        var targetWidth = dropdownWidth;
        var providerWidth = dropdownWidth;
        if (compact)
        {
            // Give the space saved on short language names to the provider and status.
            var available = Math.Max(3, right - x - 4 * button - 4 * gap - Px(26) - Px(66));
            int Measure(Button control) => TextRenderer.MeasureText(control.Text, control.Font).Width + Px(32);
            sourceWidth = Math.Min(Measure(_source), available / 3);
            targetWidth = Math.Min(Measure(_target), (available - sourceWidth) / 2);
            providerWidth = Math.Min(Measure(_providerButton), available - sourceWidth - targetWidth);
        }
        _source.SetBounds(x, y, sourceWidth, button); x = _source.Right + gap;
        _swap.SetBounds(x, y, button, button); x = _swap.Right + gap;
        _target.SetBounds(x, y, targetWidth, button); x = _target.Right + Px(8);
        _view.SetBounds(x, y, button, button); x = _view.Right + Px(12);
        _copy.SetBounds(right - button, y, button, button);
        _retry.SetBounds(_copy.Left - gap - button, y, button, button);
        _providerButton.SetBounds(x, y, providerWidth, button);
        x = _providerButton.Right + gap;
        _status.SetBounds(x, y, Math.Max(1, _retry.Left - x - Px(6)), button);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Dock == DockStyle.Top)
        {
            FluentDrawing.DockedRow(e.Graphics, ClientRectangle);
            return;
        }
        base.OnPaintBackground(e);
        FluentDrawing.Toolbar(e.Graphics, ClientRectangle, _scale, _revealProgress);
    }

    internal void SetRevealProgress(float progress)
    {
        if (_revealProgress == progress) return;
        _revealProgress = progress;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var divider = new Pen(AppTheme.Current.Border);
        e.Graphics.DrawLine(divider, _view.Right + Px(5), Px(10), _view.Right + Px(5), Height - Px(10));
    }

    internal void SelectLanguage(bool source, string code)
    {
        code = TranslationLanguages.Normalize(code, source && AllowAutoSource, source ? "en" : "zh-CN");
        if (source ? SourceLanguage == code : TargetLanguage == code) return;
        if (source) SourceLanguage = code; else TargetLanguage = code;
        DetectedLanguage = null; UpdateLanguages(); LanguagesChanged?.Invoke(false);
    }

    internal void SwapLanguages()
    {
        var source = SourceLanguage == "auto" ? TranslationLanguages.Normalize(DetectedLanguage, false, "en") : SourceLanguage;
        (SourceLanguage, TargetLanguage) = (TargetLanguage, source);
        DetectedLanguage = null; UpdateLanguages(); LanguagesChanged?.Invoke(true);
    }

    private void UpdateLanguages()
    {
        var sourceLabel = TranslationLanguages.Name(SourceLanguage);
        if (SourceLanguage == "auto")
        {
            if (!AllowAutoSource) sourceLabel = UiText.T("选择源语言");
            else if (DetectedLanguage is not null) sourceLabel = TranslationLanguages.Name(DetectedLanguage);
        }

        UpdateDropdownLabel(_source, sourceLabel);
        UpdateDropdownLabel(_target, TranslationLanguages.Name(TargetLanguage));
    }

    internal void ShowLanguages(bool source)
    {
        var owner = source ? _source : _target;
        var languages = TranslationLanguages.All.Where(language => (source && AllowAutoSource) || language.Code != "auto").ToArray();
        var selectedCode = source ? SourceLanguage : TargetLanguage;
        FluentChooser.Show(owner, owner.ClientRectangle, languages.Select(language => language.MenuLabel).ToArray(),
            Array.FindIndex(languages, language => language.Code == selectedCode),
            index => SelectLanguage(source, languages[index].Code), Px(168), TrackMenu);
    }

    public void SetProvider(TranslationProviderKind provider)
    {
        Provider = provider;
        UpdateProviderLabel();
        DetectedLanguage = null;
        UpdateLanguages();
    }

    private void ShowProviders()
    {
        var choices = TranslationProviders.Choices;
        FluentChooser.Show(_providerButton, _providerButton.ClientRectangle, choices.Select(choice => UiText.T(choice.Label)).ToArray(),
            Array.FindIndex(choices, choice => choice.Kind == Provider),
            index => ProviderRequested?.Invoke(choices[index].Kind), Px(168), TrackMenu);
    }

    private void UpdateProviderLabel() => UpdateDropdownLabel(_providerButton, TranslationProviders.Label(Provider));

    private void UpdateDropdownLabel(Button button, string value)
    {
        button.Text = value;
        button.AccessibleName = $"{UiText.T((string)button.Tag!)} · {value}";
        _tips.SetToolTip(button, value);
        if (_close is not null) PerformLayout();
    }

    private void TrackMenu(ContextMenuStrip menu)
    {
        _menus.Add(menu);
        menu.Closed += (_, _) => _menus.Remove(menu);
        menu.Disposed += (_, _) => _menus.Remove(menu);
        MenuOpening?.Invoke(menu);
    }

    public void SetOriginal(string text) => _originalText = text;
    public void SetBusy(string status)
    {
        ResultText = ""; ShowOriginal = false;
        _view.Enabled = _copy.Enabled = _retry.Enabled = false;
        _status.ForeColor = AppTheme.Current.Muted; SetStatus(status); RefreshView();
    }
    public void SetBusy(Func<string> status) { SetBusy(status()); _statusText = status; }
    public void SetProgress(int completed, int total) => SetStatus(() => Localization.LanguageService.Format("翻译中 {0}/{1}", completed, total));
    public void SetResult(TranslationResult result)
    {
        ResultText = result.Text; DetectedLanguage = result.DetectedLanguage;
        _view.Enabled = _copy.Enabled = _retry.Enabled = true;
        SetStatus(() => UiText.T("已翻译")); _tips.SetToolTip(_retry, UiText.T("重新翻译"));
        UpdateLanguages(); RefreshView();
    }
    public void SetError(string error)
    {
        ResultText = ""; _view.Enabled = _copy.Enabled = false; _retry.Enabled = true;
        _status.ForeColor = AppTheme.Current.Dark ? Color.FromArgb(255, 160, 155) : Color.FromArgb(178, 48, 42); SetStatus(error);
        _tips.SetToolTip(_retry, UiText.T("重试翻译")); RefreshView();
    }
    public void SetError(Func<string> error) { SetError(error()); _statusText = error; }
    internal void SetStatus(Func<string> status) { SetStatus(status()); _statusText = status; }
    internal void SetStatus(string status)
    {
        _statusText = null;
        _status.Text = status; _tips.SetToolTip(_status, status);
    }
    internal void ToggleView()
    {
        if (!_view.Enabled) return;
        ShowOriginal = !ShowOriginal; SetStatus(() => ShowOriginal ? UiText.T("显示原文") : UiText.T("已翻译"));
        RefreshView(); ViewChanged?.Invoke();
    }
    private void RefreshView()
    {
        _view.Selected = ShowOriginal;
        _tips.SetToolTip(_view, ShowOriginal ? UiText.T("查看译文（当前显示原文）") : UiText.T("查看原文（当前显示译文）"));
        _tips.SetToolTip(_copy, ShowOriginal ? UiText.T("复制原文") : UiText.T("复制译文"));
    }
    public void CopyText()
    {
        var text = ShowOriginal ? _originalText : ResultText; if (string.IsNullOrEmpty(text)) return;
        try { Clipboard.SetText(text); SetStatus(() => ShowOriginal ? UiText.T("原文已复制") : UiText.T("译文已复制")); }
        catch { SetStatus(() => UiText.T("复制失败，请重试")); }
    }
    public void CloseMenus() { foreach (var menu in _menus.ToArray()) if (menu.Visible) menu.Close(); }


    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            AppTheme.Changed -= ApplyTheme;
            Localization.LanguageService.Changed -= RefreshLanguage;
            CloseMenus(); var menus = _menus.ToArray(); _menus.Clear();
            var context = SynchronizationContext.Current;
            if (context is not null) context.Post(_ => { foreach (var menu in menus) menu.Dispose(); }, null);
            else foreach (var menu in menus) menu.Dispose();
            _tips.Dispose(); _contentFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
