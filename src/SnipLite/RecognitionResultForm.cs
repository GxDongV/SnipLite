namespace SnipLite;

/// <summary>A complete, selectable result. Copy is always an explicit action.</summary>
internal sealed class RecognitionResultForm : Form
{
    private static Color Ink => AppTheme.Current.Text;
    private static Color Muted => AppTheme.Current.Muted;
    private static Color Accent => AppTheme.Current.Accent;
    private readonly TextBox _content;
    private readonly Label _status;
    private readonly Button _copy;
    private readonly Button _close;
    private readonly Panel _header;
    private readonly FluentCard _card;
    private readonly Label _title;
    private readonly Label _subtitle;
    private readonly Label _kind;
    private readonly Label _count;
    private readonly Panel _icon;
    private readonly string _result;
    private readonly Font _interfaceFont;
    private readonly Font _titleFont;
    private bool? _copySucceeded;
    private readonly AppSettings? _settings;

    public RecognitionResultForm(string result, AppSettings? settings = null)
    {
        _result = result;
        _settings = settings;
        Text = UiText.T("识别结果");
        Font = _interfaceFont = InterfaceTypography.FromSettings(settings).CreateFont();
        _titleFont = new Font(Font.FontFamily, Font.Size * 1.45f, FontStyle.Bold);
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.White;
        ForeColor = Ink;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;
        MaximizeBox = false;
        TopMost = true;
        DoubleBuffered = true;

        var isLink = Uri.TryCreate(result.Trim(), UriKind.Absolute, out var uri)
                     && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        _header = new Panel { BackColor = Color.White };
        _icon = new Panel { BackColor = Color.FromArgb(234, 245, 255) };
        _icon.Paint += DrawQrIcon;
        _title = new Label { Text = UiText.T("识别成功"), Font = _titleFont };
        _subtitle = new Label { Text = UiText.T("二维码 / 条码内容"), ForeColor = Muted };
        _header.Controls.AddRange(new Control[] { _icon, _title, _subtitle });

        _card = new FluentCard();
        _kind = new Label { Text = isLink ? UiText.T("链接") : UiText.T("文本内容"), ForeColor = Muted };
        _count = new Label { Text = Localization.LanguageService.Format("{0:N0} 字符", new System.Globalization.StringInfo(result).LengthInTextElements), ForeColor = Muted, TextAlign = ContentAlignment.TopRight };
        _content = new TextBox
        {
            Text = result, Multiline = true, ReadOnly = true,
            ScrollBars = ScrollBars.None, WordWrap = true, Font = Font,
            BackColor = _card.BackColor, ForeColor = Ink,
            BorderStyle = BorderStyle.None, HideSelection = false,
            TabIndex = 2, AccessibleName = UiText.T("识别内容")
        };
        _card.Controls.AddRange(new Control[] { _kind, _count, _content });
        _close = ActionButton(UiText.T("关闭"), false);
        _close.DialogResult = DialogResult.Cancel;
        _close.TabIndex = 1;
        _copy = ActionButton(UiText.T("复制内容"), true);
        _copy.TabIndex = 0;
        _copy.Click += (_, _) => CopyResult();
        _status = new Label { ForeColor = Muted, TextAlign = ContentAlignment.MiddleLeft };

        Controls.AddRange(new Control[] { _header, _card, _status, _close, _copy });
        AcceptButton = _copy;
        CancelButton = _close;
        ActiveControl = _copy;
        ClientSize = new Size(560, 340);
        ApplyTheme();
        AppTheme.Changed += ApplyTheme;
    }

    private void ApplyTheme()
    {
        AppTheme.Apply(this);
        var palette = AppTheme.Current;
        BackColor = _header.BackColor = palette.Window;
        _card.BackColor = _content.BackColor = palette.Card;
        _icon.BackColor = palette.AccentSoft;
        _subtitle.ForeColor = _kind.ForeColor = _count.ForeColor = Muted;
        (_copy.BackColor, _copy.ForeColor) = AppTheme.AccentButtonColors(palette.Accent);
        _copy.FlatAppearance.MouseOverBackColor = palette.AccentHover;
        _copy.FlatAppearance.MouseDownBackColor = palette.AccentPressed;
        UpdateCopyFeedback();
        AppTheme.ApplyWindow(this);
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); AppTheme.ApplyWindow(this); }
    protected override void Dispose(bool disposing)
    {
        if (disposing) AppTheme.Changed -= ApplyTheme;
        try { base.Dispose(disposing); }
        finally
        {
            if (disposing) { _titleFont.Dispose(); _interfaceFont.Dispose(); }
        }
    }

    private int Px(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    protected override void OnLoad(EventArgs e)
    {
        var area = Screen.FromPoint(Win32.CursorPosition()).WorkingArea;
        // Short results stay compact; longer payloads gain reading space and
        // wrap vertically, without stretching the popup across the screen.
        var lines = _result.Replace("\r", "").Split('\n').Sum(line => Math.Max(1, (line.Length + 47) / 48));
        ClientSize = new Size(Math.Min(Px(560), area.Width - Px(32)),
            Math.Min(Px(Math.Clamp(300 + Math.Max(0, lines - 3) * 22, 300, 480)), area.Height - Px(80)));
        MinimumSize = new Size(Math.Min(Px(400), Width), Math.Min(Px(280), Height));
        Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);
        base.OnLoad(e);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_header is null || _status is null) return;
        var pad = Px(24);
        var width = Math.Max(Px(40), ClientSize.Width - pad * 2);
        var titleHeight = Math.Max(Px(32), _title.Font.Height + Px(2));
        var subtitleHeight = Math.Max(Px(20), _subtitle.Font.Height + Px(2));
        _header.SetBounds(pad, Px(22), width, titleHeight + subtitleHeight + Px(4));
        _icon.SetBounds(0, Px(2), Px(48), Px(48));
        _title.SetBounds(Px(64), 0, Math.Max(1, width - Px(64)), titleHeight);
        _subtitle.SetBounds(Px(64), titleHeight + Px(4), Math.Max(1, width - Px(64)), subtitleHeight);

        var buttonHeight = Math.Max(Px(36), Font.Height + Px(10));
        var footer = ClientSize.Height - pad - buttonHeight;
        var copyWidth = Math.Min(width / 2, Math.Max(Px(112), Math.Max(
            TextRenderer.MeasureText(UiText.T("复制内容"), Font).Width, TextRenderer.MeasureText(UiText.T("已复制"), Font).Width) + Px(18)));
        var closeWidth = Math.Min(width / 3, Math.Max(Px(76), TextRenderer.MeasureText(_close.Text, Font).Width + Px(18)));
        var statusWidth = width - copyWidth - closeWidth - Px(24);
        var statusInline = statusWidth >= TextRenderer.MeasureText(UiText.T("已复制到剪贴板"), Font).Width;
        var statusHeight = Math.Max(Px(24), Font.Height + Px(4));
        var cardTop = _header.Bottom + Px(18);
        var cardBottom = footer - (statusInline ? Px(20) : statusHeight + Px(12));
        _card.SetBounds(pad, cardTop, width, Math.Max(Px(70), cardBottom - cardTop));
        var metadataHeight = Math.Max(Px(22), Font.Height + Px(4));
        _kind.SetBounds(Px(16), Px(14), width / 2, metadataHeight);
        _count.SetBounds(width / 2, Px(14), Math.Max(1, width / 2 - Px(16)), metadataHeight);
        var contentTop = _kind.Bottom + Px(10);
        _content.SetBounds(Px(16), contentTop, Math.Max(1, width - Px(32)), Math.Max(Px(22), _card.Height - contentTop - Px(16)));
        var textHeight = TextRenderer.MeasureText(_result, _content.Font,
            new Size(Math.Max(1, _content.Width - SystemInformation.VerticalScrollBarWidth), int.MaxValue),
            TextFormatFlags.TextBoxControl | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
        _content.ScrollBars = textHeight > _content.Height ? ScrollBars.Vertical : ScrollBars.None;

        _copy.SetBounds(ClientSize.Width - pad - copyWidth, footer, copyWidth, buttonHeight);
        _close.SetBounds(_copy.Left - closeWidth - Px(12), footer, closeWidth, buttonHeight);
        _status.SetBounds(pad, statusInline ? footer : footer - statusHeight - Px(6),
            statusInline ? Math.Max(1, statusWidth) : width, statusInline ? buttonHeight : statusHeight);
    }

    private static Button ActionButton(string text, bool primary)
    {
        var button = new FluentButton
        {
            Text = text, AccentAction = primary, Cursor = Cursors.Hand
        };
        return button;
    }

    private void CopyResult()
    {
        try
        {
            Clipboard.SetText(_result);
            _copySucceeded = true;
        }
        catch
        {
            _copySucceeded = false;
        }
        UpdateCopyFeedback();
    }

    private void UpdateCopyFeedback()
    {
        var palette = AppTheme.Current;
        _copy.Text = UiText.T(_copySucceeded == true ? "已复制" : "复制内容");
        (_status.Text, _status.ForeColor) = _copySucceeded switch
        {
            true => (UiText.T("已复制到剪贴板"), palette.SuccessText),
            false => (UiText.T("复制失败，请重试"), palette.ErrorText),
            null => (_settings?.Hints.Recognition == false ? "" : UiText.T("Esc 关闭"), palette.Muted)
        };
    }

    private void DrawQrIcon(object? sender, PaintEventArgs e)
    {
        FluentIcons.Draw(e.Graphics, "qr", new Rectangle(Px(10), Px(10), Px(28), Px(28)), Accent);
    }
}
