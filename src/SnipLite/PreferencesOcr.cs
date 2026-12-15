namespace SnipLite;

internal sealed partial class PreferencesForm
{
    private void OcrModelRow()
    {
        Value(nameof(_s.OcrModel));
        var installed = EnhancedOcrModel.Local.Installed;
        int Current() => _s.OcrModel == OcrModelKind.Small && EnhancedOcrModel.Local.Installed ? 1 : 0;
        void Choose(int index)
        {
            if (index == 1 && !EnhancedOcrModel.Local.Installed && !InstallEnhancedOcr()) return;
            Set(nameof(_s.OcrModel), index == 1 ? OcrModelKind.Small : OcrModelKind.Tiny);
            if (!installed && index == 1) ShowTab(_selected);
        }
        var picker = MakeChooser(["基础型（Tiny）", "增强型（Small）"], Current, Choose);
        picker.Name = nameof(_s.OcrModel);
        if (installed) Row("识别引擎", picker);
        else
        {
            var get = new FluentButton();
            StyleButton(get, "下载增强模型…");
            get.Click += (_, _) => Choose(1);
            Row("识别引擎", picker, get);
        }
        HintText("基础型更快、更省内存。小字、混排或日文识别不准时，可切换到增强型。");
    }

    private bool InstallEnhancedOcr()
    {
        using var dialog = new FluentDialog { Text = UiText.T("增强型（Small）"), Font = Font };
        var content = dialog.CreateContent(Px(20));
        var width = Math.Min(Px(450), Screen.FromControl(this).WorkingArea.Width - Px(64));
        var title = new Label { Text = dialog.Text, Font = _sectionFont, AutoSize = true, Margin = new Padding(0, 0, 0, Px(10)) };
        dialog.EnableTitleDrag(title);
        var info = new Label
        {
            Text = UiText.T("从 GitHub Releases 下载约 25 MiB，或导入离线包。验证后自动启用，文字识别在本机完成。"),
            AutoSize = true, MaximumSize = new Size(width, 0), Margin = Padding.Empty
        };
        var status = new Label
        {
            Text = EnhancedOcrModel.PackageName, Font = _hintFont, AutoSize = true,
            MaximumSize = new Size(width, 0), Margin = new Padding(0, Px(8), 0, Px(16))
        };
        var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Width = width,
            AutoSize = true, MinimumSize = new Size(width, 0), MaximumSize = new Size(width, 0), Margin = Padding.Empty };
        var download = new FluentButton();
        var import = new FluentButton();
        var cancel = new FluentButton();
        StyleButton(download, "下载安装");
        StyleButton(import, "导入离线包…");
        StyleButton(cancel, "取消");
        actions.Controls.AddRange([download, import, cancel]);
        content.Controls.AddRange([title, info, status, actions]);
        dialog.ConfigureActions(download, cancel, status);
        using var cancellation = new CancellationTokenSource();
        var busy = false;
        dialog.FormClosing += (_, e) =>
        {
            if (!busy) return;
            e.Cancel = true;
            cancellation.Cancel();
        };
        cancel.Click += (_, _) => dialog.Close();
        download.Click += async (_, _) => await InstallAsync(null);
        import.Click += async (_, _) =>
        {
            using var file = new OpenFileDialog { Filter = "ZIP (*.zip)|*.zip" };
            if (file.ShowDialog(dialog) == DialogResult.OK) await InstallAsync(file.FileName);
        };
        async Task InstallAsync(string? path)
        {
            if (busy) return;
            busy = true;
            download.Enabled = import.Enabled = false;
            status.ForeColor = Ink;
            status.Text = "0%";
            var progress = new Progress<int>(percent => { if (busy && !status.IsDisposed) status.Text = $"{percent}%"; });
            var token = cancellation.Token;
            var success = false;
            try
            {
                if (path is null) await EnhancedOcrModel.Local.DownloadAsync(progress, token);
                else await Task.Run(async () =>
                {
                    using var input = File.OpenRead(path);
                    await EnhancedOcrModel.Local.InstallAsync(input, progress, token);
                }, token);
                success = true;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error)
            {
                AppLog.Write("Enhanced OCR installation", error);
                status.ForeColor = AppTheme.Current.ErrorText;
                status.Text = UiText.T("安装失败。请检查网络或离线包版本后重试。");
            }
            finally
            {
                busy = false;
                if (token.IsCancellationRequested) dialog.Close();
                else if (success) dialog.DialogResult = DialogResult.OK;
                else download.Enabled = import.Enabled = true;
            }
        }
        return dialog.ShowDialog(this) == DialogResult.OK;
    }
}
