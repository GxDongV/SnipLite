using System.Net.Http;
using System.Security.Cryptography;

namespace SnipLite;

internal sealed partial class PreferencesForm
{
    private bool? ConfigureAi(AiProvider ai)
    {
        AiConnection? current = null;
        try { current = ai.Store.Load(); }
        catch (InvalidOperationException ex) { Toast.Error(ex.Message); }
        return ShowAiDialog(ai, current, ai.Store, null);
    }

    private bool? ShowAiDialog(AiProvider ai, AiConnection? current, TranslatorSecretStore<AiConnection> store, HttpClient? client)
    {
        using var dialog = new FluentDialog { Text = UiText.T(ai.Label), Font = Font };
        using var lifetime = new CancellationTokenSource();
        var panel = dialog.CreateContent(Px(20));
        var width = Math.Min(Px(460), Screen.FromControl(this).WorkingArea.Width - Px(64));
        AddTranslatorTitle(dialog, panel, width);
        Label Caption(string text, int gap) => new()
        {
            Text = UiText.T(text, _s.DisplayLanguage), AutoSize = true, UseMnemonic = false,
            MaximumSize = new Size(width, 0), Margin = new Padding(0, 0, 0, Px(gap))
        };

        var status = Caption("", 12);
        var responses = current?.Responses == true;
        Button? protocol = null;
        if (ai == AiProviders.Compatible)
        {
            protocol = MakeChooser(["Chat Completions", "Responses"], responses ? 1 : 0,
                i => { responses = i == 1; status.Text = ""; });
            protocol.Width = width;
            protocol.Margin = new Padding(0, 0, 0, Px(12));
            panel.Controls.AddRange([Caption("API", 4), protocol]);
        }

        TextBox? address = null;
        Button? regionChooser = null;
        var region = 0;
        if (ai.BaseUrl == null)
        {
            var initial = current?.BaseUrl ?? ai.LocalAddress ?? "";
            var label = "Base URL";
            if (ai.Kind == TranslationProviderKind.Qwen)
            {
                label = "Workspace ID / Base URL";
                var regions = AiProvider.QwenRegions;
                var savedRegion = Array.FindIndex(regions, r => initial.Contains("." + r + ".maas.aliyuncs.com/"));
                if (savedRegion >= 0)
                {
                    region = savedRegion;
                    var workspace = new Uri(initial).Host.Split('.')[0];
                    if (ai.ResolveAddress(workspace, regions[region]) == initial) initial = workspace;
                }
                regionChooser = MakeChooser(regions, region, i =>
                {
                    region = i;
                });
                regionChooser.Width = Px(152);
            }
            address = AddTranslatorField(panel, width, label, initial, false, action: regionChooser);
            address.PlaceholderText = ai.Kind switch
            {
                TranslationProviderKind.Qwen => "ws-…",
                TranslationProviderKind.AzureOpenAI => "https://{resource}.openai.azure.com/openai/v1",
                _ => "https://example.com/v1"
            };
        }
        string Endpoint() => ai.ResolveAddress(address?.Text ?? "", AiProvider.QwenRegions[region]);
        string KeyLabel() => AiProvider.IsLocal(Endpoint()) ? UiText.T("API Key（可选）") : "API Key";
        var savedKey = current?.Key.Length > 0;
        var keyLabel = savedKey ? "API Key  ·  " + UiText.T("已配置，留空保留原密钥") : KeyLabel();
        var keyCaption = new Label();
        var key = AddTranslatorField(panel, width, keyLabel, "", true, keyCaption);
        if (savedKey) key.PlaceholderText = "••••••••••••";
        var models = ai.Models;
        var index = Math.Max(0, Array.IndexOf(models, current?.Model));
        status.AutoSize = false;
        status.Size = new Size(width, Font.Height * 2 + Px(6));
        status.AutoEllipsis = true;
        TextBox? customModel = null;
        FluentButton? fetch = null;
        Control model;
        if (models.Length == 0)
        {
            var azure = ai.Kind == TranslationProviderKind.AzureOpenAI;
            if (!azure) fetch = ActionButton("获取模型");
            customModel = AddTranslatorField(panel, width, azure ? "部署名称" : "Model ID", current?.Model ?? "", false, action: fetch);
            model = customModel;
        }
        else
        {
            model = MakeChooser(models, index, i => { index = i; status.Text = ""; });
            model.AccessibleName = UiText.T("模型");
            model.Width = width;
            model.Margin = new Padding(0, 0, 0, Px(12));
            panel.Controls.AddRange([Caption("模型", 4), model]);
        }
        var hint = Caption("", 8);
        void UpdateHint()
        {
            var endpoint = Endpoint();
            var notice = ai.LocalAddress != null || AiProvider.IsLocal(endpoint)
                ? UiText.T("请确认本机服务使用本地模型，云端模型可能产生费用。")
                : ai.AcceptsAddress(endpoint) ? Localization.LanguageService.Format("识别文字将发送至 {0}，可能产生费用。", new Uri(endpoint).Host)
                : UiText.T("识别文字将发送至所填地址，可能产生费用。");
            hint.Text = notice + Environment.NewLine + UiText.T("测试仅发送“你好”和“保存文件”。");
        }
        UpdateHint();
        hint.Font = _hintFont;
        hint.AccessibleRole = AccessibleRole.StaticText;
        panel.Controls.AddRange([hint, status]);

        FluentButton ActionButton(string text)
        {
            var button = new FluentButton();
            StyleButton(button, text);
            button.Margin = Padding.Empty;
            button.Width = Math.Max(Px(80), button.Width);
            return button;
        }

        var test = ActionButton("测试翻译");
        var save = ActionButton("保存");
        var cancel = ActionButton("取消");
        var remove = ActionButton("删除配置");
        cancel.DialogResult = DialogResult.Cancel;
        var actions = new Panel { Width = width, Height = save.Height, Margin = Padding.Empty };
        save.Left = width - save.Width;
        cancel.Left = save.Left - Px(8) - cancel.Width;
        actions.Controls.AddRange([save, cancel, test]);
        if (current != null)
        {
            remove.Left = test.Right + Px(8);
            if (remove.Right > cancel.Left - Px(8))
            {
                remove.Left = 0;
                remove.Top = save.Height + Px(8);
                actions.Height = remove.Bottom;
            }
            actions.Controls.Add(remove);
        }
        panel.Controls.Add(actions);
        dialog.ConfigureActions(save, cancel, hint);
        dialog.ActiveControl = current != null || ai.LocalAddress != null ? model : address ?? key;

        bool addressEdited = false;
        AiConnection Draft() => new(key.Text.Length == 0 && !addressEdited ? current?.Key ?? "" : key.Text.Trim(),
            customModel?.Text.Trim() ?? models[index], Endpoint(), responses);
        void UpdateControls(bool busy)
        {
            if (address != null) address.Enabled = !busy;
            if (protocol != null) protocol.Enabled = !busy;
            if (regionChooser != null) regionChooser.Enabled = !busy && !Uri.TryCreate(address!.Text, UriKind.Absolute, out _);
            var draft = Draft();
            if (fetch != null) fetch.Enabled = !busy && ai.ValidServer(draft);
            key.Enabled = model.Enabled = remove.Enabled = !busy;
            test.Enabled = save.Enabled = !busy && ai.Valid(draft);
        }
        if (address != null) address.TextChanged += (_, _) => AddressChanged();
        if (regionChooser != null) regionChooser.TextChanged += (_, _) => AddressChanged();
        void AddressChanged()
        {
            addressEdited = true;
            key.PlaceholderText = "";
            keyCaption.Text = key.AccessibleName = KeyLabel();
            key.Clear();
            UpdateHint();
            status.Text = !ai.AcceptsAddress(Endpoint()) ? UiText.T("请检查服务地址与所选平台是否匹配。")
                : savedKey && !AiProvider.IsLocal(Endpoint()) ? UiText.T("请重新输入 API Key。") : "";
            status.ForeColor = AppTheme.Current.Muted;
            UpdateControls(false);
        }
        if (customModel != null) customModel.TextChanged += (_, _) => { status.Text = ""; UpdateControls(false); };
        key.TextChanged += (_, _) => { status.Text = ""; UpdateControls(false); };
        UpdateControls(false);
        dialog.FormClosed += (_, _) => lifetime.Cancel();

        void ShowStatus(string text, bool error)
        {
            status.ForeColor = error ? AppTheme.Current.ErrorText : AppTheme.Current.Text;
            status.Text = text;
        }

        if (fetch != null && customModel != null) fetch.Click += async (_, _) =>
        {
            var token = lifetime.Token;
            UpdateControls(true);
            ShowStatus(UiText.T("正在获取模型…"), false);
            string[] choices;
            try
            {
                choices = await AiProviders.ListModelsAsync(ai, Draft(), client, token);
                if (token.IsCancellationRequested) return;
                if (choices.Length == 0) throw new InvalidDataException();
            }
            catch (Exception)
            {
                if (!token.IsCancellationRequested) ShowStatus(UiText.T("未获取到模型，请检查配置或手动输入模型 ID。"), true);
                return;
            }
            finally { if (!token.IsCancellationRequested) UpdateControls(false); }
            status.Text = "";
            FluentChooser.Show(fetch, new Rectangle(-fetch.Left, 0, width, fetch.Height), choices,
                Array.IndexOf(choices, customModel.Text), i => customModel.Text = choices[i]);
        };

        test.Click += async (_, _) =>
        {
            var token = lifetime.Token;
            var provider = new AiTranslationProvider(ai, client, Draft());
            UpdateControls(true);
            ShowStatus(UiText.T("正在翻译…"), false);
            try
            {
                string[] sample = ["你好", "保存文件"];
                var result = await provider.TranslatePageAsync(string.Join("\n", sample), sample, "auto", "en", token);
                if (token.IsCancellationRequested) return;
                if (result.Missing > 0) ShowStatus(UiText.T("翻译服务返回了无效结果，请稍后重试。"), true);
                else ShowStatus(string.Join(Environment.NewLine, sample.Select((s, i) => $"{s}  →  {result.Results[i].Text}")), false);
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    ShowStatus(ex is InvalidOperationException ? ex.Message : UiText.T("翻译失败，请检查网络后重试。"), true);
            }
            finally { if (!token.IsCancellationRequested) UpdateControls(false); }
        };

        bool deleted = false;
        void Save(AiConnection? value)
        {
            try
            {
                store.Save(value);
                deleted = value is null;
                dialog.DialogResult = DialogResult.OK;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
            {
                ShowStatus(UiText.T("无法保存 AI 配置，请检查目录权限。"), true);
            }
        }
        save.Click += (_, _) => Save(Draft());
        remove.Click += (_, _) =>
        {
            if (MessageBox.Show(dialog, UiText.T("删除此 AI 配置及密钥？"), dialog.Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                Save(null);
        };
        return dialog.ShowDialog(this) == DialogResult.OK ? !deleted : null;
    }
}
