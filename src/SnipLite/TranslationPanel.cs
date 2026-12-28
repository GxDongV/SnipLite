using System.Drawing.Drawing2D;

namespace SnipLite;

/// <summary>A single options row below the unchanged annotation toolbar.</summary>
internal sealed class TranslationPanel : UserControl
{
    private Color Surface => Dock == DockStyle.Top ? AppTheme.Current.Window : AppTheme.Current.Card;
    private FluentToolbarButton? _close;
    private bool _showShortcutHints = true;

    internal void UpdateShortcutHints(bool enabled)
    {
        _showShortcutHints = enabled;
        if (_close is not null) _tips.SetToolTip(_close, UiText.T(enabled ? "Esc 关闭" : "关闭"));
    }

    internal void DockInPreview(Action close)
    {
        Dock = DockStyle.Top;
        _close = MakeIconButton("Esc 关闭", close, "close");
        UpdateShortcutHints(_showShortcutHints);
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
    private readonly FluentToolbarButton _copy;
    private readonly Action<string> _writeClipboard;
    private readonly Button _retry;
    private readonly FluentToolbarButton _compare;
    private TranslationComparison? _comparison;
    private bool _started;
    private bool _collapsed;
    private IReadOnlyList<TranslationPair> _pairs = [];
    internal RectangleF Highlight { get; private set; }
    internal Func<Rectangle>? ComparisonArea;
    internal Func<Rectangle>? ComparisonViewport;
    internal bool Comparing { get; private set; }
    internal Func<Rectangle>? ComparisonObstacle;
    internal Func<TranslationComparison.ToolbarRows>? ComparisonRows;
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

    public TranslationPanel(float scale, string source, string target, Color? accent = null, TranslationProviderKind provider = TranslationProviderKind.Google, InterfaceTypography? typography = null,
        Action<string>? writeClipboard = null)
    {
        _writeClipboard = writeClipboard ?? Clipboard.SetText;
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
        _view = MakeIconButton("原位翻译", () => SelectMode(false), "");
        // Clicking from comparison switches modes. Only a press that began in-place is a peek.
        _view.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && !Comparing && ResultText.Length > 0)
            {
                _view.Capture = true;
                PreviewOriginal(true);
            }
        };
        _view.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) PreviewOriginal(false); };
        _view.MouseCaptureChanged += (_, _) => { if (!_view.Capture) PreviewOriginal(false); };
        _view.LostFocus += (_, _) => PreviewOriginal(false);
        _compare = MakeIconButton("对照", () => SelectMode(true), "");
        _copy = MakeIconButton("复制译文", CopyText, "copy");
        VisibleChanged += (_, _) =>
        {
            if (Visible) SyncReader();
            else
            {
                PreviewOriginal(false);
                _started = false;
                _comparison?.Dispose();
                _comparison = null;
                Highlight = RectangleF.Empty;
            }
        };
        _retry = MakeIconButton("重新翻译", () => RetryRequested?.Invoke(), "update");
        _tips.SetToolTip(_retry, UiText.T("重新翻译"));
        _providerButton = MakeDropdown("翻译服务", ShowProviders);
        _status = new StatusLabel { BackColor = Surface, ForeColor = AppTheme.Current.Muted, Font = _contentFont };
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
        _tips.SetToolTip(_compare, UiText.T("对照"));
        UpdateLanguages();
        UpdateProviderLabel();
        UpdateShortcutHints(_showShortcutHints);
        _tips.SetToolTip(_swap, UiText.T("交换源语言和目标语言"));
        _tips.SetToolTip(_retry, UiText.T("重新翻译"));
        if (_statusText is not null) SetStatus(_statusText);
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

    // Label.AutoEllipsis still measures wrapped lines, shifting long messages toward the top.
    private sealed class StatusLabel : Label
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (_status is null) return;
        var compact = Width < Px(680);
        var button = compact ? Px(28) : Math.Max(Px(AnnotationBar.RowButtonSize), Height - Px(10));
        var x = Px(_close is null ? 5 : 6); var y = (Height - button) / 2; var gap = Px(compact ? 2 : 6);
        var right = Width - x;
        if (_close is not null)
        {
            _close.SetBounds(right - button, y, button, button);
            right = _close.Left - gap;
        }
        var mode = Math.Max(button, Math.Min(Px(76), (right - x) / 10));
        var available = Math.Max(3, right - x - 3 * button - 2 * mode - 7 * gap - Px(compact ? 32 : 66));
        var field = Math.Min(Px(120), available / 3);
        int FieldWidth(Button control) => Math.Min(field, TextRenderer.MeasureText(control.Text, control.Font).Width
            + (int)Math.Ceiling(36 * control.DeviceDpi / 96f));
        var sourceWidth = FieldWidth(_source);
        var providerWidth = FieldWidth(_providerButton);
        var targetWidth = Math.Min(Px(154), available - sourceWidth - providerWidth);
        _source.SetBounds(x, y, sourceWidth, button); x = _source.Right + gap;
        _swap.SetBounds(x, y, button, button); x = _swap.Right + gap;
        _target.SetBounds(x, y, targetWidth, button); x = _target.Right + gap;
        _providerButton.SetBounds(x, y, providerWidth, button);
        _copy.SetBounds(right - button, y, button, button);
        _retry.SetBounds(_copy.Left - gap - button, y, button, button);
        _compare.SetBounds(_retry.Left - gap - mode, y, mode, button);
        _view.SetBounds(_compare.Left - mode, y, mode, button);
        x = _providerButton.Right + gap;
        _status.SetBounds(x, y, Math.Max(1, _view.Left - x - gap), button);
        RefreshView();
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
        e.Graphics.DrawLine(divider, _compare.Right + Px(1), Px(10), _compare.Right + Px(1), Height - Px(10));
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

    private void ShowProviders() => TranslationProviders.ShowChoices(_providerButton, Provider,
        provider => ProviderRequested?.Invoke(provider), Px(168), TrackMenu, configuredOnly: true);

    private void UpdateProviderLabel() => UpdateDropdownLabel(_providerButton, TranslationProviders.Label(Provider));

    private void UpdateDropdownLabel(Button button, string value)
    {
        button.Text = value;
        button.AccessibleName = $"{UiText.T((string)button.Tag!)} · {value}";
        _tips.SetToolTip(button, value);
        PerformLayout();
    }

    private void TrackMenu(ContextMenuStrip menu)
    {
        _menus.Add(menu);
        menu.Closed += (_, _) => _menus.Remove(menu);
        menu.Disposed += (_, _) => _menus.Remove(menu);
        MenuOpening?.Invoke(menu);
    }

    internal void BeginTranslation(bool compare)
    {
        // Only a new session inherits the preference. A new crop replaces content in place.
        if (!_started)
        {
            Comparing = compare;
            _collapsed = false;
        }
        _started = true;
        _originalText = "";
        DetectedLanguage = null;
        SetBusy(() => UiText.T("正在识别…"));
        SyncReader();
    }

    public void SetOriginal(string text) => _originalText = text;
    public void SetBusy(string status)
    {
        ResultText = "";
        _pairs = [];
        PreviewOriginal(false);
        SetHighlight(RectangleF.Empty);
        _copy.Enabled = _retry.Enabled = false;
        _status.ForeColor = AppTheme.Current.Muted;
        SetStatus(status);
        RefreshView();
    }
    public void SetBusy(Func<string> status) { SetBusy(status()); _statusText = status; }
    public void SetProgress(int completed, int total) => SetStatus(() => Localization.LanguageService.Format("翻译中 {0}/{1}", completed, total));
    public void SetResult(TranslationResult result, IReadOnlyList<TranslationPair>? pairs = null)
    {
        ResultText = result.Text;
        DetectedLanguage = result.DetectedLanguage;
        _pairs = pairs ?? [new TranslationPair(_originalText, ResultText, RectangleF.Empty)];
        _comparison?.SetContent(_pairs);
        _copy.Enabled = ResultText.Length > 0;
        _retry.Enabled = true;
        SetStatus(() => UiText.T("已翻译"));
        _tips.SetToolTip(_retry, UiText.T("重新翻译"));
        UpdateLanguages();
        RefreshView();
    }
    public void SetError(string error)
    {
        SetBusy(error);
        _retry.Enabled = true;
        _status.ForeColor = AppTheme.Current.ErrorText;
        _tips.SetToolTip(_retry, UiText.T("重试翻译"));
    }
    public void SetError(Func<string> error) { SetError(error()); _statusText = error; }

    internal void SetStatus(Func<string> status) { SetStatus(status()); _statusText = status; }
    internal void SetStatus(string status)
    {
        _statusText = null;
        _status.Text = status.ReplaceLineEndings(" ");
        _tips.SetToolTip(_status, status);
        if (_pairs.Count == 0) _comparison?.SetMessage(status);
    }

    private void PreviewOriginal(bool pressed)
    {
        if (ShowOriginal == pressed) return;
        ShowOriginal = pressed;
        ViewChanged?.Invoke();
    }

    private void RefreshView()
    {
        void Mode(FluentToolbarButton button, string label, string fallback, string hint, bool selected)
        {
            button.Selected = selected;
            button.Text = label;
            button.IconId = TextRenderer.MeasureText(label, button.Font).Width <= button.Width - Px(4) ? "" : fallback;
            button.AccessibleName = hint;
            _tips.SetToolTip(button, hint);
        }
        Mode(_view, UiText.T("原位"), "eye", Comparing ? UiText.T("原位翻译") : UiText.T("按住查看原文，松开恢复译文"), !Comparing);
        Mode(_compare, UiText.T("对照"), "compare", UiText.T("对照翻译"), Comparing && !_collapsed);
        _tips.SetToolTip(_copy, UiText.T("复制译文"));
    }

    internal void ArrangeComparison()
    {
        if (_comparison is null || Parent is not { } host || !Comparing || _collapsed) return;
        _comparison.Arrange(ComparisonViewport?.Invoke() ?? host.ClientRectangle,
            ComparisonArea?.Invoke() ?? host.ClientRectangle, ComparisonObstacle?.Invoke() ?? Bounds,
            ComparisonRows?.Invoke() ?? default);
    }

    internal bool CollapseComparison()
    {
        if (!Comparing || _collapsed || !Visible) return false;
        _collapsed = true;
        SyncReader();
        return true;
    }

    private void SelectMode(bool compare)
    {
        if (Comparing == compare && !_collapsed) return;
        PreviewOriginal(false);
        Comparing = compare;
        _collapsed = false;
        SyncReader();
    }

    private void SetHighlight(RectangleF bounds)
    {
        if (bounds == Highlight) return;
        Highlight = bounds;
        ViewChanged?.Invoke();
    }

    private void SyncReader()
    {
        if (!Visible || Parent is not { } host) return;
        if (Comparing && !_collapsed)
        {
            if (_comparison is null)
            {
                _comparison = new TranslationComparison(_contentFont, () => CollapseComparison(), Copy, SetHighlight)
                    { Visible = false };
                host.Controls.Add(_comparison);
                if (_pairs.Count > 0) _comparison.SetContent(_pairs);
                else _comparison.SetMessage(_status.Text);
            }
            ArrangeComparison();
            _comparison.Show();
            _comparison.BringToFront();
            if (Dock == DockStyle.None) BringToFront();
        }
        else
        {
            _comparison?.Hide();
            SetHighlight(RectangleF.Empty);
        }
        RefreshView();
        ViewChanged?.Invoke();
    }

    private void CopyText() => Copy(TranslationCopy.Result, _copy);
    private void Copy(TranslationCopy kind, FluentToolbarButton sender)
    {
        if (_pairs.Count == 0) return;
        var text = kind switch
        {
            TranslationCopy.Source => _originalText,
            TranslationCopy.Bilingual => string.Join(Environment.NewLine + Environment.NewLine,
                _pairs.Select(p => p.Source + Environment.NewLine + p.Result)),
            _ => ResultText
        };
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            _writeClipboard(text);
            sender.ShowFeedback(UiText.T("已复制"));
            SetStatus(() => kind switch
            {
                TranslationCopy.Source => UiText.T("原文已复制"),
                TranslationCopy.Bilingual => UiText.T("已复制"),
                _ => UiText.T("译文已复制")
            });
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            sender.ShowFeedback(UiText.T("复制失败，请重试"), failed: true);
            SetStatus(() => UiText.T("复制失败，请重试"));
        }
    }
    public void CloseMenus() { foreach (var menu in _menus.ToArray()) if (menu.Visible) menu.Close(); }


    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _comparison?.Dispose();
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
